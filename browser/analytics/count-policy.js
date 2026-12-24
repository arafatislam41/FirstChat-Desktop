export const COUNTER_MODES = Object.freeze({
  LIVE: 'live',
  FULL_HISTORY: 'full-history',
  OFFLINE_EXPORT: 'offline-export',
});

export const MESSAGE_KINDS = Object.freeze([
  'text',
  'photo',
  'video',
  'voice',
  'sticker',
  'gif',
  'link',
  'reel',
  'attachment',
  'file',
  'unknown',
]);

export const EVENT_KINDS = Object.freeze([
  'audio-call',
  'video-call',
  'missed-call',
  'reaction',
  'system',
  'unsent',
  'deleted',
]);

const WINDOWS_1252_BYTES = Object.freeze({
  0x20ac: 0x80,
  0x201a: 0x82,
  0x0192: 0x83,
  0x201e: 0x84,
  0x2026: 0x85,
  0x2020: 0x86,
  0x2021: 0x87,
  0x02c6: 0x88,
  0x2030: 0x89,
  0x0160: 0x8a,
  0x2039: 0x8b,
  0x0152: 0x8c,
  0x017d: 0x8e,
  0x2018: 0x91,
  0x2019: 0x92,
  0x201c: 0x93,
  0x201d: 0x94,
  0x2022: 0x95,
  0x2013: 0x96,
  0x2014: 0x97,
  0x02dc: 0x98,
  0x2122: 0x99,
  0x0161: 0x9a,
  0x203a: 0x9b,
  0x0153: 0x9c,
  0x017e: 0x9e,
  0x0178: 0x9f,
});

export function repairMojibake(value) {
  const text = String(value ?? '').normalize('NFC');
  if (!/(?:Ã.|Â.|à.)/u.test(text) || !globalThis.TextDecoder) return text;
  try {
    const bytes = Uint8Array.from([...text], (character) => {
      const codePoint = character.codePointAt(0);
      const byte = codePoint <= 0xff ? codePoint : WINDOWS_1252_BYTES[codePoint];
      if (byte == null) throw new TypeError('Not a Windows-1252 mojibake sequence.');
      return byte;
    });
    const repaired = new TextDecoder('utf-8', { fatal: true }).decode(bytes);
    return /[\u0980-\u09ff]/u.test(repaired) ? repaired.normalize('NFC') : text;
  } catch {
    return text;
  }
}

export function normalizeSender(value) {
  return repairMojibake(value).normalize('NFC').replace(/\s+/gu, ' ').trim().toLocaleLowerCase();
}

export function stableMessageIdentity(record = {}) {
  const identity = record.id ?? record.message_id ?? record.messageId;
  return typeof identity === 'string' || Number.isSafeInteger(identity) ? String(identity) : null;
}

export function isReelLink(value) {
  return (
    typeof value === 'string' &&
    /^https?:\/\/(?:[a-z0-9-]+\.)*(?:facebook\.com|instagram\.com)\/(?:share\/r|reels?)\/[a-z0-9_-]+/i.test(
      value,
    )
  );
}
function collection(value) {
  return Array.isArray(value) && value.length > 0;
}

/**
 * Classifies one user-visible record. Reactions attached to a message do not turn it
 * into a separate message; explicit reaction records are excluded entirely.
 */
export function classifyMessageRecord(record = {}) {
  const type = String(record.type ?? record.event_type ?? '')
    .trim()
    .toLocaleLowerCase();
  if (record.is_unsent === true || type.includes('unsent'))
    return { countable: false, eventKind: 'unsent' };
  if (record.deleted === true || record.is_deleted === true || type.includes('deleted'))
    return { countable: false, eventKind: 'deleted' };
  if (type.includes('reaction') || record.reaction === true)
    return { countable: false, eventKind: 'reaction' };
  if (record.call_duration != null || type.includes('call')) {
    const detail = String(record.call_type ?? type).toLocaleLowerCase();
    return {
      countable: false,
      eventKind: detail.includes('missed')
        ? 'missed-call'
        : detail.includes('video')
          ? 'video-call'
          : 'audio-call',
    };
  }
  if (
    ['subscribe', 'unsubscribe', 'system', 'event', 'notification'].some((token) => type.includes(token))
  )
    return { countable: false, eventKind: 'system' };
  if (['typing', 'separator', 'timestamp'].some((token) => type.includes(token)))
    return { countable: false, eventKind: 'system' };

  const url =
    record.share?.link ??
    record.share?.url ??
    (typeof record.share === 'string' ? record.share : undefined);
  const text = typeof record.content === 'string' ? record.content.trim() : '';
  const plainLink = /^https?:\/\/[^\s]+$/i.test(text);
  if (
    type === 'reel' ||
    type === 'reels' ||
    record.reel ||
    isReelLink(url) ||
    (plainLink && isReelLink(text))
  )
    return { countable: true, kind: 'reel' };
  if (type === 'link' || url || plainLink) return { countable: true, kind: 'link' };
  const kind =
    collection(record.audio_files) || collection(record.audioFiles)
      ? 'voice'
      : collection(record.videos)
        ? 'video'
        : collection(record.photos)
          ? 'photo'
          : record.sticker
            ? 'sticker'
            : collection(record.gifs)
              ? 'gif'
              : record.share
                ? 'link'
                : collection(record.files)
                  ? 'file'
                  : collection(record.attachments)
                    ? 'attachment'
                    : String(record.content ?? '').trim()
                      ? 'text'
                      : 'unknown';
  if (kind === 'unknown') return { countable: false, eventKind: 'system' };
  return { countable: true, kind };
}

export function timestampMilliseconds(value) {
  if (value instanceof Date) return Number.isFinite(value.getTime()) ? value.getTime() : null;
  const numeric = typeof value === 'number' ? value : Number(value);
  if (!Number.isFinite(numeric) || numeric <= 0) return null;
  return numeric < 100_000_000_000 ? Math.round(numeric * 1000) : Math.round(numeric);
}
