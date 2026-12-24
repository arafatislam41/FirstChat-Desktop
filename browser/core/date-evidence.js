import { normalizeText } from '../shared/config.js';

export const PRECISION = Object.freeze({
  UNKNOWN: 0,
  RELATIVE: 1,
  ESTIMATED: 2,
  VERIFIED_DATE: 3,
  EXACT: 4,
});

const ENGLISH_MONTHS = Object.freeze({
  january: 0,
  february: 1,
  march: 2,
  april: 3,
  may: 4,
  june: 5,
  july: 6,
  august: 7,
  september: 8,
  october: 9,
  november: 10,
  december: 11,
});
const BENGALI_MONTHS = Object.freeze({
  জানুয়ারি: 0,
  জানুয়ারি: 0,
  ফেব্রুয়ারি: 1,
  ফেব্রুয়ারি: 1,
  মার্চ: 2,
  এপ্রিল: 3,
  মে: 4,
  জুন: 5,
  জুলাই: 6,
  আগস্ট: 7,
  সেপ্টেম্বর: 8,
  অক্টোবর: 9,
  নভেম্বর: 10,
  ডিসেম্বর: 11,
});
const BENGALI_DIGITS = Object.freeze({
  '০': '0',
  '১': '1',
  '২': '2',
  '৩': '3',
  '৪': '4',
  '৫': '5',
  '৬': '6',
  '৭': '7',
  '৮': '8',
  '৯': '9',
});
const WEEKDAYS = Object.freeze({
  sunday: 0,
  monday: 1,
  tuesday: 2,
  wednesday: 3,
  thursday: 4,
  friday: 5,
  saturday: 6,
});
const SHORT_MONTHS = Object.freeze({
  jan: 0,
  feb: 1,
  mar: 2,
  apr: 3,
  may: 4,
  jun: 5,
  jul: 6,
  aug: 7,
  sep: 8,
  oct: 9,
  nov: 10,
  dec: 11,
});

export function bengaliDigitsToAscii(value) {
  return String(value ?? '').replace(/[০-৯]/gu, (digit) => BENGALI_DIGITS[digit]);
}

export function validDate(year, month, day, hour = 0, minute = 0) {
  const date = new Date(year, month, day, hour, minute, 0, 0);
  return date.getFullYear() === year &&
    date.getMonth() === month &&
    date.getDate() === day &&
    date.getHours() === hour &&
    date.getMinutes() === minute
    ? date
    : null;
}

function makeEvidence(date, precision, source, bounds = {}) {
  if (!date || Number.isNaN(date.getTime())) return null;
  const timestamp = date.getTime();
  return {
    timestamp,
    precision,
    confidence: Object.keys(PRECISION).find((key) => PRECISION[key] === precision) || 'UNKNOWN',
    source,
    lowerBound: bounds.lowerBound ?? timestamp,
    upperBound: bounds.upperBound ?? timestamp,
  };
}

function dateEvidence(date, source) {
  if (!date) return null;
  const lowerBound = new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime();
  return makeEvidence(new Date(lowerBound), PRECISION.VERIFIED_DATE, source, {
    lowerBound,
    upperBound: new Date(lowerBound).setHours(23, 59, 59, 999),
  });
}

function estimatedDateEvidence(date, source, extra = {}) {
  if (!date) return null;
  const lowerBound = new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime();
  return {
    ...makeEvidence(new Date(lowerBound), PRECISION.ESTIMATED, source, {
      lowerBound,
      upperBound: new Date(lowerBound).setHours(23, 59, 59, 999),
    }),
    ...extra,
  };
}

function unknownEvidence(source, reason) {
  return {
    timestamp: null,
    precision: PRECISION.UNKNOWN,
    confidence: 'UNKNOWN',
    source,
    reason,
    lowerBound: null,
    upperBound: null,
  };
}

function parseTime(hourText, minuteText, meridiem) {
  const hour = Number(hourText);
  const minute = Number(minuteText);
  if (!Number.isInteger(hour) || !Number.isInteger(minute) || minute > 59 || hour < 0) return null;
  if (meridiem) {
    if (hour < 1 || hour > 12) return null;
    return [(hour % 12) + (meridiem.toLowerCase() === 'pm' ? 12 : 0), minute];
  }
  return hour <= 23 ? [hour, minute] : null;
}

function absoluteEvidence(year, month, day, time, source) {
  const date = validDate(
    Number(year),
    Number(month),
    Number(day),
    time ? time[0] : 0,
    time ? time[1] : 0,
  );
  return time ? makeEvidence(date, PRECISION.EXACT, source) : dateEvidence(date, source);
}

function calendarShift(now, amount, unit) {
  const value = new Date(now.getTime());
  if (unit === 'month' || unit === 'year') {
    const months = unit === 'month' ? amount : amount * 12;
    const originalDay = value.getDate();
    value.setDate(1);
    value.setMonth(value.getMonth() - months);
    const daysInTargetMonth = new Date(value.getFullYear(), value.getMonth() + 1, 0).getDate();
    value.setDate(Math.min(originalDay, daysInTargetMonth));
    return value;
  }
  const milliseconds = { minute: 60000, hour: 3600000, day: 86400000, week: 604800000 }[unit];
  return new Date(value.getTime() - amount * milliseconds);
}

function relativeEvidence(now, amount, unit, source) {
  const estimate = calendarShift(now, amount, unit);
  const slack =
    unit === 'minute'
      ? 60000
      : unit === 'hour'
        ? 3600000
        : unit === 'day'
          ? 86400000
          : unit === 'week'
            ? 604800000
            : unit === 'month'
              ? 2678400000
              : 31622400000;
  return makeEvidence(estimate, PRECISION.RELATIVE, source, {
    lowerBound: estimate.getTime() - slack,
    upperBound: estimate.getTime() + slack,
  });
}

function parseRelative(text, now, source) {
  const english = text.match(
    /^(\d+)\s*(minute|min|m|hour|hr|h|day|d|week|w|month|mo|year|y)s?\s*(?:ago)?$/u,
  );
  if (english) {
    const aliases = {
      minute: 'minute',
      min: 'minute',
      m: 'minute',
      hour: 'hour',
      hr: 'hour',
      h: 'hour',
      day: 'day',
      d: 'day',
      week: 'week',
      w: 'week',
      month: 'month',
      mo: 'month',
      year: 'year',
      y: 'year',
    };
    return relativeEvidence(now, Number(english[1]), aliases[english[2]], source);
  }
  const bengali = text.match(/^(\d+)\s*(মিনিট|ঘণ্টা|ঘন্টা|দিন|সপ্তাহ|মাস|বছর)\s*(?:আগে)?$/u);
  if (bengali) {
    const aliases = {
      মিনিট: 'minute',
      ঘণ্টা: 'hour',
      ঘন্টা: 'hour',
      দিন: 'day',
      সপ্তাহ: 'week',
      মাস: 'month',
      বছর: 'year',
    };
    return relativeEvidence(now, Number(bengali[1]), aliases[bengali[2]], source);
  }
  return null;
}

/** Parses visible date evidence without inventing unavailable precision. */
export function parseTimestampEvidence(raw, { now = new Date(), source = 'unknown' } = {}) {
  const reference = new Date(now);
  if (Number.isNaN(reference.getTime())) throw new TypeError('now must be a valid date');
  const original = bengaliDigitsToAscii(raw).normalize('NFC').trim();
  const text = normalizeText(original);
  if (!text) return null;

  if (/\s+(?:asia\/dhaka|bdt|বাংলাদেশ সময়)$/u.test(text)) {
    const plain = text.replace(/\s+(?:asia\/dhaka|bdt|বাংলাদেশ সময়)$/u, '');
    const value = parseTimestampEvidence(plain, { now, source });
    if (!value || value.precision < 3) return value;
    const date = new Date(value.timestamp);
    const timestamp = Date.UTC(
      date.getFullYear(),
      date.getMonth(),
      date.getDate(),
      date.getHours() - 6,
      date.getMinutes(),
    );
    return {
      ...value,
      timestamp,
      lowerBound: timestamp,
      upperBound: timestamp + (value.precision === 3 ? 86399999 : 0),
      zone: 'Asia/Dhaka',
    };
  }
  let match = text.match(
    /message sent\s+(january|february|march|april|may|june|july|august|september|october|november|december)\s+(\d{1,2}),\s*(\d{4}),\s*(\d{1,2}):(\d{2})\s*(am|pm)/u,
  );
  if (match) {
    const time = parseTime(match[4], match[5], match[6]);
    return time ? absoluteEvidence(match[3], ENGLISH_MONTHS[match[1]], match[2], time, source) : null;
  }

  if (/^\d{4}-\d{2}-\d{2}t/u.test(text) && /(?:z|[+-]\d{2}:?\d{2})$/u.test(text))
    return makeEvidence(new Date(text), PRECISION.EXACT, source);

  match = text.match(/(\d{4})-(\d{1,2})-(\d{1,2})(?:[ t](\d{1,2}):(\d{2})(?:\s*(am|pm))?)?/u);
  if (match) {
    const time = match[4] ? parseTime(match[4], match[5], match[6]) : null;
    return match[4] && !time
      ? null
      : absoluteEvidence(match[1], Number(match[2]) - 1, match[3], time, source);
  }

  match = text.match(
    /(january|february|march|april|may|june|july|august|september|october|november|december)\s+(\d{1,2}),?\s+(\d{4})(?:,?\s*(?:at\s*)?(\d{1,2}):(\d{2})\s*(am|pm)?)?/u,
  );
  if (match) {
    const time = match[4] ? parseTime(match[4], match[5], match[6]) : null;
    return match[4] && !time
      ? null
      : absoluteEvidence(match[3], ENGLISH_MONTHS[match[1]], match[2], time, source);
  }

  match = text.match(
    /(\d{1,2})\s+(january|february|march|april|may|june|july|august|september|october|november|december)\s+(\d{4})(?:\s+(\d{1,2}):(\d{2})\s*(am|pm)?)?/u,
  );
  if (match) {
    const time = match[4] ? parseTime(match[4], match[5], match[6]) : null;
    return match[4] && !time
      ? null
      : absoluteEvidence(match[3], ENGLISH_MONTHS[match[2]], match[1], time, source);
  }

  match = text.match(
    /(\d{1,2})\s+(জানুয়ারি|জানুয়ারি|ফেব্রুয়ারি|ফেব্রুয়ারি|মার্চ|এপ্রিল|মে|জুন|জুলাই|আগস্ট|সেপ্টেম্বর|অক্টোবর|নভেম্বর|ডিসেম্বর)\s+(\d{4})(?:\s+(\d{1,2}):(\d{2})\s*(am|pm)?)?/u,
  );
  if (match) {
    const time = match[4] ? parseTime(match[4], match[5], match[6]) : null;
    return match[4] && !time
      ? null
      : absoluteEvidence(match[3], BENGALI_MONTHS[match[2]], match[1], time, source);
  }

  match = text.match(
    /\b(jan|feb|mar|apr|may|jun|jul|aug|sep|sept|oct|nov|dec)\.?\s+(\d{1,2})(?:\s+(\d{1,2}):(\d{2})\s*(am|pm)?)?\b/u,
  );
  if (match) {
    const key = match[1] === 'sept' ? 'sep' : match[1];
    const time = match[3] ? parseTime(match[3], match[4], match[5]) : null;
    if (match[3] && !time) return null;
    const month = SHORT_MONTHS[key],
      day = Number(match[2]);
    if (!validDate(2000, month, day)) return null;
    return { ...unknownEvidence(source, 'missing-year'), month, day, time };
  }

  match = text.match(/(\d{1,2})\/(\d{1,2})\/(\d{4})/u);
  if (match) {
    const first = Number(match[1]);
    const second = Number(match[2]);
    if (first > 12 && second <= 12) return absoluteEvidence(match[3], second - 1, first, null, source);
    if (second > 12 && first <= 12) return absoluteEvidence(match[3], first - 1, second, null, source);
    return unknownEvidence(source, 'ambiguous-numeric-date');
  }

  const startToday = new Date(reference.getFullYear(), reference.getMonth(), reference.getDate());
  if (['today', 'আজ'].includes(text)) return dateEvidence(startToday, source);
  if (['yesterday', 'গতকাল'].includes(text))
    return dateEvidence(new Date(new Date(startToday).setDate(startToday.getDate() - 1)), source);
  if (['day before yesterday', 'পরশু'].includes(text))
    return dateEvidence(new Date(startToday.getTime() - 172800000), source);
  if (Object.hasOwn(WEEKDAYS, text))
    return dateEvidence(
      new Date(startToday.getTime() - ((reference.getDay() - WEEKDAYS[text] + 7) % 7) * 86400000),
      source,
    );

  return parseRelative(text, reference, source);
}
