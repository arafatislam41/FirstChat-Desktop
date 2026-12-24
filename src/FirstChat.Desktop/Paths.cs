namespace FirstChat;

public static class Paths
{
    public static string Root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FirstChat Desktop");
    public static string Db => Path.Combine(Root, "FirstChat.db");
    public static void Log(string code)
    {
        try
        {
            string log = Path.Combine(Root, "events.jsonl");
            if (File.Exists(log) && new FileInfo(log).Length > 512000) File.Move(log, log + ".old", true);
            File.AppendAllText(log, JsonSerializer.Serialize(new { utc = DateTime.UtcNow, code }) + Environment.NewLine);
        }
        catch (IOException) { }
    }
}
