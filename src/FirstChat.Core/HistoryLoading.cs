using System.Text.Json.Serialization;
namespace FirstChat;

[JsonConverter(typeof(JsonStringEnumConverter<HistoryBlock>))]
public enum HistoryBlock { None, Loading, Syncing, Offline, Restore, Login, Call, Changed, Unavailable, Recheck }

// Contains only aggregate counters and a closed set of status codes.
public sealed record HistoryStats(HistoryBlock Reason,int Retries,long WaitMs,int SlowestLoadMs);

public interface IHistoryGuard
{
    Task<HistoryBlock> CheckHistoryAsync(string thread,CancellationToken ct);
}

internal sealed class HistoryInterrupted(HistoryBlock reason) : Exception
{
    public HistoryBlock Reason { get; }=reason;
}

// Time controls scheduling only. Only the counter and range verifier can
// decide if the next observation actually proved an ordered overlap.
internal sealed class HistoryLoading(ScanControl control, Action<HistoryBlock> notify)
{
    readonly Queue<int> loads=new();
    long activeWait,waitTotal,excluded,requested;
    int attempts,retries,slowest,clean,staleReads;
    long? request;
    bool delayed;
    public HistoryBlock Reason {get;private set;}
    public HistoryStats Stats => new(Reason,retries,waitTotal,slowest);
    public bool Careful => delayed && clean<3;
    public int EdgeDelay => delayed ? Math.Clamp(RecentSlow,6500,12000) : 1500;
    int RecentSlow => loads.Count==0 ? 0 : loads.Max();
    int Budget => Math.Clamp(RecentSlow*3,105000,180000);
    public bool Expired => activeWait>=Budget || attempts>=90;
    long Now => Environment.TickCount64-control.PausedMilliseconds-excluded;

    public void Interrupt(HistoryBlock reason)
    {
        Reason=reason;
        delayed=true;
        clean=0;
        control.ObserveClean(false);
    }
    public void ClearReason() => Reason=HistoryBlock.None;

    public async Task Wait(HistoryBlock reason,CancellationToken ct)
    {
        if(reason is HistoryBlock.Restore or HistoryBlock.Login or HistoryBlock.Unavailable or HistoryBlock.Changed)
            throw new HistoryInterrupted(reason);
        if(reason==HistoryBlock.Call)
        {
            Reason=reason;
            control.ObserveClean(false);
            notify(reason);
            long start=Now;
            await control.Wait(2000,ct);
            excluded+=Math.Max(0,Now-start);
            return;
        }
        Interrupt(reason);
        if(Expired) throw new HistoryInterrupted(reason);
        int delay=Math.Min(2500,200*++attempts);
        retries++;
        notify(reason);
        long before=Now;
        await control.Wait(delay,ct);
        long elapsed=Math.Max(delay,Now-before);
        activeWait+=elapsed;
        waitTotal+=elapsed;
        requested+=delay;
    }

    public async Task Move(IConversationAdapter adapter,string route,string action,CancellationToken ct)
    {
        if(action=="older" && Careful) action="careful";
        if(action is "older" or "careful") request??=Now;
        if(action is "latest" or "backtrack") request=null;
        await adapter.MoveAsync(route,action,ct);
    }

    public void Progress(bool overlap)
    {
        if(overlap && request is long start)
        {
            int elapsed=(int)Math.Clamp(Math.Max(requested,Now-start),0,180000);
            if(loads.Count==8) loads.Dequeue();
            loads.Enqueue(elapsed);
            slowest=Math.Max(slowest,elapsed);
            if(elapsed>=2500) { delayed=true; clean=0; }
            else clean=Math.Min(3,clean+1);
        }
        request=null;
        activeWait=requested=attempts=0;
        ClearReason();
    }

    // A pause invalidates the observation, not the conversation. Callers
    // must discard the proposed write and obtain fresh evidence on resume.
    public async Task<bool> Guard(IConversationAdapter adapter,string thread,CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var reason=adapter is IHistoryGuard guard
            ? await guard.CheckHistoryAsync(thread,ct) : HistoryBlock.None;
        ct.ThrowIfCancellationRequested();
        // Pausing cannot make a replaced transcript safe to retry.
        if(reason is not (HistoryBlock.None or HistoryBlock.Recheck)) throw new HistoryInterrupted(reason);
        if(control.Paused)
        {
            await control.Wait(0,ct);
            return false;
        }
        if(reason==HistoryBlock.Recheck)
        {
            // A same-transcript mutation invalidates just the proposed write.
            // Do not spend the missing-history budget on small visual updates.
            if(++staleReads>3) throw new HistoryInterrupted(HistoryBlock.Changed);
            await control.Wait(150*staleReads,ct);
            return false;
        }
        staleReads=0;
        return true;
    }

    public static string Describe(HistoryBlock reason) => reason switch
    {
        HistoryBlock.Restore => "Restore history in Messenger, then resume this scan.",
        HistoryBlock.Login => "Sign in to Messenger, then reopen the original chat.",
        HistoryBlock.Offline => "Connection lost. Count held until reconnected.",
        HistoryBlock.Syncing => "Waiting for Messenger to sync history.",
        HistoryBlock.Call => "Call in progress. Waiting without counting.",
        HistoryBlock.Unavailable => "History unavailable. Verify access in Messenger.",
        HistoryBlock.Changed => "Page changed. Reopen the original chat and resume.",
        _ => "Waiting for missing message rows"
    };
}
