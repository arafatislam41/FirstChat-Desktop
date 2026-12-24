const packageMetadata={version:'1.0.0-beta.1'};

export const APP = Object.freeze({
  name: 'FirstChat',
  version: packageMetadata.version,
  repository: 'https://github.com/arafatislam41/FirstChat',
  checkpointSchema: 2,
});

export const SEARCH_MODES = Object.freeze({
  EXHAUSTIVE: 'exhaustive',
  QUICK: 'quick',
  SMART: 'smart',
  DEEP: 'deep',
  TARGET_DATE: 'target-date',
});

export const DEFAULT_SETTINGS = Object.freeze({
  disabledKeywords: [],
  searchMode: SEARCH_MODES.EXHAUSTIVE,
  language: 'bn',
  theme: 'system',
  customKeywords: [],
  enabledCategories: [],
  targetDate: '',
  checkpointRetentionDays: 7,
  autoResume: false,
  panelPosition: null,
});

// These are the 48 queries shipped in v4.2. Keep them available across all compatible
// plans; variants below are curated and are deduplicated at runtime.
export const LEGACY_SEARCH_PHRASES = Object.freeze([
  'আসসালামু আলাইকুম',
  'আসসালামুয়ালাইকুম',
  'আসসালামুআলাইকুম',
  'Assalamu Alaikum',
  'Assalamualaikum',
  'Assalam Alaikum',
  'ওয়ালাইকুম আসসালাম',
  'ওয়ালাইকুম সালাম',
  'ওয়ালাইকুমুস সালাম',
  'Wa Alaikum Assalam',
  'Walaikum Assalam',
  'Walaikum Salam',
  'Good Morning',
  'Goodmorning',
  'Gud Morning',
  'গুড মর্নিং',
  'গুডমর্নিং',
  'শুভ সকাল',
  'Good Night',
  'Goodnight',
  'Gud Night',
  'গুড নাইট',
  'গুডনাইট',
  'শুভ রাত্রি',
  'আল্লাহ হাফেজ',
  'আল্লাহ হাফিজ',
  'আল্লাহ্ হাফেজ',
  'Allah Hafez',
  'Allah Hafiz',
  'Allah Hafej',
  'কেমন আছো',
  'কেমন আছ',
  'কেমন আছেন',
  'Kemon acho',
  'Kemon aso',
  'Kmn acho',
  'কি করো',
  'কী করো',
  'কি কর',
  'Ki koro',
  'Ki koros',
  'Ki korcho',
  'ভালো থেকো',
  'ভাল থেকো',
  'ভালো থাকবেন',
  'Bhalo theko',
  'Valo theko',
  'Valo thaiko',
]);

// Variants are intentionally meaningful and avoid one-character queries.
export const KEYWORD_GROUPS = Object.freeze(
  [
    [
      'salam-bn',
      1,
      [
        'আসসালামু আলাইকুম',
        'আসসালামুয়ালাইকুম',
        'আসসালামুআলাইকুম',
        'আসসালাম আলাইকুম',
        'সালাম আলাইকুম',
        'আসালামু আলাইকুম',
        'আসসালামুয়ালাইকুম',
        'আসসালামু আলাইকুম ভাই',
        'আসসালামু আলাইকুম আপু',
        'সালাম',
      ],
    ],
    [
      'salam-en',
      1,
      [
        'Assalamu Alaikum',
        'Assalamualaikum',
        'Assalam Alaikum',
        'Asalamu Alaikum',
        'Assalamu Alaykum',
        'Assalam o Alaikum',
        'Assalamu Alaikum brother',
        'Assalamu Alaikum sister',
        'Salam Alaikum',
        'Assalamu alikum',
      ],
    ],
    [
      'reply-bn',
      1,
      [
        'ওয়ালাইকুম আসসালাম',
        'ওয়ালাইকুম সালাম',
        'ওয়ালাইকুমুস সালাম',
        'ওয়ালাইকুম আসসালাম',
        'ওয়ালাইকুম আসসালাম ভাই',
        'ওয়ালাইকুম আসসালাম আপু',
        'ওয়া আলাইকুম আসসালাম',
        'ওয়ালাইকুম সালাম ভাই',
        'সালামের উত্তর',
        'ওয়ালাইকুমুসসালাম',
      ],
    ],
    [
      'reply-en',
      1,
      [
        'Wa Alaikum Assalam',
        'Walaikum Assalam',
        'Walaikum Salam',
        'Waalaikumussalam',
        'Walaikumussalam',
        'Waalikum Assalam',
        'Walaikum as salam',
        'Wa alaikum salam',
        'Walaikum Assalam bhai',
        'Walaikum Assalam apu',
      ],
    ],
    [
      'hello',
      1,
      ['Hello', 'Helo', 'Hallo', 'Helloo', 'Hellooo', 'Hi there', 'Hi', 'Hii', 'Hiii', 'Hey'],
    ],
    [
      'hello-bn',
      1,
      [
        'হাই',
        'হ্যালো',
        'হেলো',
        'হ্যাল্লো',
        'হাই কেমন আছো',
        'হ্যালো কেমন আছো',
        'হ্যালো ভাই',
        'হ্যালো আপু',
        'হাই বন্ধু',
        'হেই',
      ],
    ],
    [
      'morning-en',
      2,
      [
        'Good Morning',
        'Goodmorning',
        'Gud Morning',
        'Gd Morning',
        'Morning',
        'Good morning dear',
        'Morning bro',
        'Morning apu',
        'Good morning friend',
        'Morning friend',
      ],
    ],
    [
      'morning-bn',
      2,
      [
        'গুড মর্নিং',
        'গুডমর্নিং',
        'শুভ সকাল',
        'সুপ্রভাত',
        'গুড মর্নিং ভাই',
        'গুড মর্নিং আপু',
        'শুভ সকাল বন্ধু',
        'সকাল ভালো',
        'গুড মর্নিং বন্ধু',
        'শুভ সকাল ভাই',
      ],
    ],
    [
      'night-en',
      2,
      [
        'Good Night',
        'Goodnight',
        'Gud Night',
        'Gd Night',
        'Night',
        'Good night dear',
        'Night bro',
        'Night apu',
        'Sleep well',
        'Sweet dreams',
      ],
    ],
    [
      'night-bn',
      2,
      [
        'গুড নাইট',
        'গুডনাইট',
        'শুভ রাত্রি',
        'শুভ রাত্রি',
        'রাত ভালো কাটুক',
        'ভালো ঘুমাও',
        'গুড নাইট ভাই',
        'গুড নাইট আপু',
        'শুভ রাত্রি বন্ধু',
        'ঘুমাও ভালো করে',
      ],
    ],
    [
      'farewell-en',
      2,
      [
        'Allah Hafez',
        'Allah Hafiz',
        'Allah Hafej',
        'Allahafez',
        'Allah Hafezz',
        'Khoda Hafez',
        'Take care',
        'Bye',
        'Goodbye',
        'See you',
        'Bhalo theko',
        'Valo theko',
        'Valo thaiko',
      ],
    ],
    [
      'farewell-bn',
      2,
      [
        'আল্লাহ হাফেজ',
        'আল্লাহ হাফিজ',
        'আল্লাহ্ হাফেজ',
        'খোদা হাফেজ',
        'ভালো থেকো',
        'ভাল থেকো',
        'ভালো থাকবেন',
        'বিদায়',
        'আবার কথা হবে',
        'সাবধানে থেকো',
      ],
    ],
    [
      'how-are-you-bn',
      3,
      [
        'কেমন আছো',
        'কেমন আছ',
        'কেমন আছেন',
        'কেমন আছো তুমি',
        'তুমি কেমন আছো',
        'ভালো আছো',
        'কি খবর',
        'কী খবর',
        'সব ভালো',
        'কেমন আছেন আপনি',
      ],
    ],
    [
      'how-are-you-en',
      3,
      [
        'Kemon acho',
        'Kemon aso',
        'Kmn acho',
        'Kmn aso',
        'Kemon achen',
        'Kmn asen',
        'Ki obostha',
        'Ki khobor',
        'Kemon acho tumi',
        'Bhalo acho',
      ],
    ],
    [
      'what-doing-bn',
      3,
      [
        'কি করো',
        'কী করো',
        'কি কর',
        'কি করছো',
        'কী করছো',
        'কি করতেছো',
        'কী করতেছো',
        'এখন কি করো',
        'কি খবর তোমার',
        'ব্যস্ত নাকি',
      ],
    ],
    [
      'what-doing-en',
      3,
      [
        'Ki koro',
        'Ki koros',
        'Ki korcho',
        'Ki korteso',
        'Ki krtaso',
        'Ekhon ki koro',
        'Ki khobor tomar',
        'Busy naki',
        'Ki koro tumi',
        'Ki korteso ekhon',
      ],
    ],
    [
      'thanks',
      4,
      [
        'Thanks',
        'Thank You',
        'Thankyou',
        'Thnx',
        'Tnx',
        'ধন্যবাদ',
        'অনেক ধন্যবাদ',
        'থ্যাংকস',
        'থ্যাংক ইউ',
        'Thank u',
      ],
    ],
    [
      'introduction-en',
      4,
      [
        'My name is',
        'I am',
        'This is',
        'Nice to meet you',
        'Pleased to meet you',
        'Where are you from',
        'Can we talk',
        'May I know you',
        'Who are you',
        'Introduce yourself',
      ],
    ],
    [
      'introduction-bn',
      4,
      [
        'আমার নাম',
        'আমি',
        'পরিচয় দাও',
        'তোমার নাম কি',
        'আপনার নাম কি',
        'কোথায় থাকো',
        'কোথায় থাকেন',
        'পরিচিত হই',
        'কথা বলা যাবে',
        'তুমি কে',
      ],
    ],
    [
      'education',
      5,
      [
        'Which class',
        'কোন ক্লাসে',
        'কোন কলেজে',
        'কোন বিশ্ববিদ্যালয়ে',
        'পড়াশোনা কেমন',
        'Study',
        'University',
        'College',
        'School',
        'Exam',
      ],
    ],
    [
      'friendly-bn',
      5,
      [
        'বন্ধু হবে',
        'ফ্রেন্ড হবে',
        'বন্ধু হিসেবে',
        'কথা বলবো',
        'কথা বলব',
        'আড্ডা দিবো',
        'গল্প করি',
        'চেনা যায়',
        'তোমাকে চিনি',
        'ফ্রেন্ড রিকুয়েস্ট',
      ],
    ],
    [
      'friendly-en',
      5,
      [
        'Be friends',
        'Can we be friends',
        'Lets talk',
        'Let us talk',
        'Chat with me',
        'Do you know me',
        'Friend request',
        'Talk later',
        'Stay in touch',
        'Nice talking to you',
      ],
    ],
    [
      'variants',
      5,
      [
        'আসসালামু আলাইকম',
        'আসসালামু আলায়কুম',
        'Assalamu Alaikom',
        'Assalamualikum',
        'Assalamualaikumm',
        'Assalamu Walaikum',
        'Assalamualaekum',
        'Assalamualaykum',
        'Salam',
        'Walaikumassalam',
        'গুড মর্নিংগ',
        'সকাল',
        'Gud mrng',
        'Good mrng',
        'GM',
        'শুভরাত্রি',
        'ঘুমাও',
        'ঘুমাবো',
        'ঘুমাই',
        'Good n8',
        'Gud n8',
        'Gn',
        'Ghumao',
        'Ghumabo',
        'Ghumai',
        'আল্লাহাফেজ',
        'আল্লাহ হাফেয',
        'আল্লাহাফিজ',
        'Allah Hafeez',
        'Allah Hafees',
        'Byee',
        'কি করেন',
        'খাইছো',
        'খেয়েছো',
        'আছো',
        'শুনো',
        'এই',
        'আচ্ছা',
        'হুম',
        'জি',
        'হ্যাঁ',
        'Hlw',
        'Ki koro?',
        'Ki koren',
        'Ki kro',
        'Khaiso',
        'Khaicho',
        'Kheyecho',
        'Acho',
        'Aso',
        'Accha',
        'Acha',
        'Hmm',
        'Hum',
        'Ji',
        'Okay',
        'Okk',
      ],
    ],
  ].map(([id, tier, phrases]) => Object.freeze({ id, tier, phrases: Object.freeze(phrases) })),
);

export function normalizeText(value) {
  return String(value ?? '')
    .normalize('NFC')
    .replace(/\s+/gu, ' ')
    .trim()
    .toLocaleLowerCase();
}

export function createSearchPlan(
  mode = SEARCH_MODES.EXHAUSTIVE,
  customKeywords = [],
  enabledCategories = [],
  disabledKeywords = [],
) {
  const selectedMode = Object.values(SEARCH_MODES).includes(mode) ? mode : SEARCH_MODES.SMART;
  const categorySet = new Set(Array.isArray(enabledCategories) ? enabledCategories.map(String) : []);
  const selectedGroups = KEYWORD_GROUPS.filter(
    (group) => !categorySet.size || categorySet.has(group.id),
  );
  const seen = new Set(disabledKeywords.map(normalizeText));
  const add = (value, tier, group) => {
    const normalized = normalizeText(value);
    if (normalized.length < 2 || seen.has(normalized)) return null;
    seen.add(normalized);
    return { value: String(value).trim(), normalized, tier, group, custom: group === 'custom' };
  };
  const entries = [];
  for (const value of Array.isArray(customKeywords) ? customKeywords : []) {
    const entry = add(value, 0, 'custom');
    if (entry) entries.push(entry);
  }
  const groups =
    selectedMode === SEARCH_MODES.QUICK
      ? selectedGroups.filter((group) => group.tier <= 2)
      : [SEARCH_MODES.EXHAUSTIVE, SEARCH_MODES.TARGET_DATE, SEARCH_MODES.DEEP].includes(selectedMode)
        ? selectedGroups
        : selectedGroups.filter((group) => group.tier <= 4);
  if (selectedMode === SEARCH_MODES.SMART || selectedMode === SEARCH_MODES.TARGET_DATE) {
    for (const group of groups) {
      const entry = add(group.phrases[0], group.tier, group.id);
      if (entry) entries.push(entry);
    }
  }
  for (const group of groups) {
    const values = selectedMode === SEARCH_MODES.QUICK ? group.phrases.slice(0, 1) : group.phrases;
    for (const value of values) {
      const entry = add(value, group.tier, group.id);
      if (entry) entries.push(entry);
    }
  }
  return selectedMode === SEARCH_MODES.DEEP ? entries.filter((x) => x.group !== 'variants') : entries;
}
