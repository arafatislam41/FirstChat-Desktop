var FC = (() => {
  var __defProp = Object.defineProperty;
  var __getOwnPropDesc = Object.getOwnPropertyDescriptor;
  var __getOwnPropNames = Object.getOwnPropertyNames;
  var __hasOwnProp = Object.prototype.hasOwnProperty;
  var __export = (target, all) => {
    for (var name in all)
      __defProp(target, name, { get: all[name], enumerable: true });
  };
  var __copyProps = (to, from, except, desc) => {
    if (from && typeof from === "object" || typeof from === "function") {
      for (let key of __getOwnPropNames(from))
        if (!__hasOwnProp.call(to, key) && key !== except)
          __defProp(to, key, { get: () => from[key], enumerable: !(desc = __getOwnPropDesc(from, key)) || desc.enumerable });
    }
    return to;
  };
  var __toCommonJS = (mod) => __copyProps(__defProp({}, "__esModule", { value: true }), mod);

  // browser/desktop.js
  var desktop_exports = {};
  __export(desktop_exports, {
    dispose: () => dispose,
    run: () => run
  });

  // browser/shared/config.js
  var packageMetadata = { version: "1.0.0-beta.3" };
  var APP = Object.freeze({
    name: "FirstChat",
    version: packageMetadata.version,
    repository: "https://github.com/arafatislam41/FirstChat",
    checkpointSchema: 2
  });
  var SEARCH_MODES = Object.freeze({
    EXHAUSTIVE: "exhaustive",
    QUICK: "quick",
    SMART: "smart",
    DEEP: "deep",
    TARGET_DATE: "target-date"
  });
  var DEFAULT_SETTINGS = Object.freeze({
    disabledKeywords: [],
    searchMode: SEARCH_MODES.EXHAUSTIVE,
    language: "bn",
    theme: "system",
    customKeywords: [],
    enabledCategories: [],
    targetDate: "",
    checkpointRetentionDays: 7,
    autoResume: false,
    panelPosition: null
  });
  var LEGACY_SEARCH_PHRASES = Object.freeze([
    "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1 \u0986\u09B2\u09BE\u0987\u0995\u09C1\u09AE",
    "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1\u09AF\u09BC\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE",
    "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1\u0986\u09B2\u09BE\u0987\u0995\u09C1\u09AE",
    "Assalamu Alaikum",
    "Assalamualaikum",
    "Assalam Alaikum",
    "\u0993\u09AF\u09BC\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE \u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE",
    "\u0993\u09AF\u09BC\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE \u09B8\u09BE\u09B2\u09BE\u09AE",
    "\u0993\u09AF\u09BC\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE\u09C1\u09B8 \u09B8\u09BE\u09B2\u09BE\u09AE",
    "Wa Alaikum Assalam",
    "Walaikum Assalam",
    "Walaikum Salam",
    "Good Morning",
    "Goodmorning",
    "Gud Morning",
    "\u0997\u09C1\u09A1 \u09AE\u09B0\u09CD\u09A8\u09BF\u0982",
    "\u0997\u09C1\u09A1\u09AE\u09B0\u09CD\u09A8\u09BF\u0982",
    "\u09B6\u09C1\u09AD \u09B8\u0995\u09BE\u09B2",
    "Good Night",
    "Goodnight",
    "Gud Night",
    "\u0997\u09C1\u09A1 \u09A8\u09BE\u0987\u099F",
    "\u0997\u09C1\u09A1\u09A8\u09BE\u0987\u099F",
    "\u09B6\u09C1\u09AD \u09B0\u09BE\u09A4\u09CD\u09B0\u09BF",
    "\u0986\u09B2\u09CD\u09B2\u09BE\u09B9 \u09B9\u09BE\u09AB\u09C7\u099C",
    "\u0986\u09B2\u09CD\u09B2\u09BE\u09B9 \u09B9\u09BE\u09AB\u09BF\u099C",
    "\u0986\u09B2\u09CD\u09B2\u09BE\u09B9\u09CD \u09B9\u09BE\u09AB\u09C7\u099C",
    "Allah Hafez",
    "Allah Hafiz",
    "Allah Hafej",
    "\u0995\u09C7\u09AE\u09A8 \u0986\u099B\u09CB",
    "\u0995\u09C7\u09AE\u09A8 \u0986\u099B",
    "\u0995\u09C7\u09AE\u09A8 \u0986\u099B\u09C7\u09A8",
    "Kemon acho",
    "Kemon aso",
    "Kmn acho",
    "\u0995\u09BF \u0995\u09B0\u09CB",
    "\u0995\u09C0 \u0995\u09B0\u09CB",
    "\u0995\u09BF \u0995\u09B0",
    "Ki koro",
    "Ki koros",
    "Ki korcho",
    "\u09AD\u09BE\u09B2\u09CB \u09A5\u09C7\u0995\u09CB",
    "\u09AD\u09BE\u09B2 \u09A5\u09C7\u0995\u09CB",
    "\u09AD\u09BE\u09B2\u09CB \u09A5\u09BE\u0995\u09AC\u09C7\u09A8",
    "Bhalo theko",
    "Valo theko",
    "Valo thaiko"
  ]);
  var KEYWORD_GROUPS = Object.freeze(
    [
      [
        "salam-bn",
        1,
        [
          "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1 \u0986\u09B2\u09BE\u0987\u0995\u09C1\u09AE",
          "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1\u09AF\u09BC\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE",
          "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1\u0986\u09B2\u09BE\u0987\u0995\u09C1\u09AE",
          "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE \u0986\u09B2\u09BE\u0987\u0995\u09C1\u09AE",
          "\u09B8\u09BE\u09B2\u09BE\u09AE \u0986\u09B2\u09BE\u0987\u0995\u09C1\u09AE",
          "\u0986\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1 \u0986\u09B2\u09BE\u0987\u0995\u09C1\u09AE",
          "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1\u09DF\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE",
          "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1 \u0986\u09B2\u09BE\u0987\u0995\u09C1\u09AE \u09AD\u09BE\u0987",
          "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1 \u0986\u09B2\u09BE\u0987\u0995\u09C1\u09AE \u0986\u09AA\u09C1",
          "\u09B8\u09BE\u09B2\u09BE\u09AE"
        ]
      ],
      [
        "salam-en",
        1,
        [
          "Assalamu Alaikum",
          "Assalamualaikum",
          "Assalam Alaikum",
          "Asalamu Alaikum",
          "Assalamu Alaykum",
          "Assalam o Alaikum",
          "Assalamu Alaikum brother",
          "Assalamu Alaikum sister",
          "Salam Alaikum",
          "Assalamu alikum"
        ]
      ],
      [
        "reply-bn",
        1,
        [
          "\u0993\u09AF\u09BC\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE \u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE",
          "\u0993\u09AF\u09BC\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE \u09B8\u09BE\u09B2\u09BE\u09AE",
          "\u0993\u09AF\u09BC\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE\u09C1\u09B8 \u09B8\u09BE\u09B2\u09BE\u09AE",
          "\u0993\u09DF\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE \u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE",
          "\u0993\u09AF\u09BC\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE \u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE \u09AD\u09BE\u0987",
          "\u0993\u09AF\u09BC\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE \u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE \u0986\u09AA\u09C1",
          "\u0993\u09DF\u09BE \u0986\u09B2\u09BE\u0987\u0995\u09C1\u09AE \u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE",
          "\u0993\u09AF\u09BC\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE \u09B8\u09BE\u09B2\u09BE\u09AE \u09AD\u09BE\u0987",
          "\u09B8\u09BE\u09B2\u09BE\u09AE\u09C7\u09B0 \u0989\u09A4\u09CD\u09A4\u09B0",
          "\u0993\u09DF\u09BE\u09B2\u09BE\u0987\u0995\u09C1\u09AE\u09C1\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE"
        ]
      ],
      [
        "reply-en",
        1,
        [
          "Wa Alaikum Assalam",
          "Walaikum Assalam",
          "Walaikum Salam",
          "Waalaikumussalam",
          "Walaikumussalam",
          "Waalikum Assalam",
          "Walaikum as salam",
          "Wa alaikum salam",
          "Walaikum Assalam bhai",
          "Walaikum Assalam apu"
        ]
      ],
      [
        "hello",
        1,
        ["Hello", "Helo", "Hallo", "Helloo", "Hellooo", "Hi there", "Hi", "Hii", "Hiii", "Hey"]
      ],
      [
        "hello-bn",
        1,
        [
          "\u09B9\u09BE\u0987",
          "\u09B9\u09CD\u09AF\u09BE\u09B2\u09CB",
          "\u09B9\u09C7\u09B2\u09CB",
          "\u09B9\u09CD\u09AF\u09BE\u09B2\u09CD\u09B2\u09CB",
          "\u09B9\u09BE\u0987 \u0995\u09C7\u09AE\u09A8 \u0986\u099B\u09CB",
          "\u09B9\u09CD\u09AF\u09BE\u09B2\u09CB \u0995\u09C7\u09AE\u09A8 \u0986\u099B\u09CB",
          "\u09B9\u09CD\u09AF\u09BE\u09B2\u09CB \u09AD\u09BE\u0987",
          "\u09B9\u09CD\u09AF\u09BE\u09B2\u09CB \u0986\u09AA\u09C1",
          "\u09B9\u09BE\u0987 \u09AC\u09A8\u09CD\u09A7\u09C1",
          "\u09B9\u09C7\u0987"
        ]
      ],
      [
        "morning-en",
        2,
        [
          "Good Morning",
          "Goodmorning",
          "Gud Morning",
          "Gd Morning",
          "Morning",
          "Good morning dear",
          "Morning bro",
          "Morning apu",
          "Good morning friend",
          "Morning friend"
        ]
      ],
      [
        "morning-bn",
        2,
        [
          "\u0997\u09C1\u09A1 \u09AE\u09B0\u09CD\u09A8\u09BF\u0982",
          "\u0997\u09C1\u09A1\u09AE\u09B0\u09CD\u09A8\u09BF\u0982",
          "\u09B6\u09C1\u09AD \u09B8\u0995\u09BE\u09B2",
          "\u09B8\u09C1\u09AA\u09CD\u09B0\u09AD\u09BE\u09A4",
          "\u0997\u09C1\u09A1 \u09AE\u09B0\u09CD\u09A8\u09BF\u0982 \u09AD\u09BE\u0987",
          "\u0997\u09C1\u09A1 \u09AE\u09B0\u09CD\u09A8\u09BF\u0982 \u0986\u09AA\u09C1",
          "\u09B6\u09C1\u09AD \u09B8\u0995\u09BE\u09B2 \u09AC\u09A8\u09CD\u09A7\u09C1",
          "\u09B8\u0995\u09BE\u09B2 \u09AD\u09BE\u09B2\u09CB",
          "\u0997\u09C1\u09A1 \u09AE\u09B0\u09CD\u09A8\u09BF\u0982 \u09AC\u09A8\u09CD\u09A7\u09C1",
          "\u09B6\u09C1\u09AD \u09B8\u0995\u09BE\u09B2 \u09AD\u09BE\u0987"
        ]
      ],
      [
        "night-en",
        2,
        [
          "Good Night",
          "Goodnight",
          "Gud Night",
          "Gd Night",
          "Night",
          "Good night dear",
          "Night bro",
          "Night apu",
          "Sleep well",
          "Sweet dreams"
        ]
      ],
      [
        "night-bn",
        2,
        [
          "\u0997\u09C1\u09A1 \u09A8\u09BE\u0987\u099F",
          "\u0997\u09C1\u09A1\u09A8\u09BE\u0987\u099F",
          "\u09B6\u09C1\u09AD \u09B0\u09BE\u09A4\u09CD\u09B0\u09BF",
          "\u09B6\u09C1\u09AD \u09B0\u09BE\u09A4\u09CD\u09B0\u09BF",
          "\u09B0\u09BE\u09A4 \u09AD\u09BE\u09B2\u09CB \u0995\u09BE\u099F\u09C1\u0995",
          "\u09AD\u09BE\u09B2\u09CB \u0998\u09C1\u09AE\u09BE\u0993",
          "\u0997\u09C1\u09A1 \u09A8\u09BE\u0987\u099F \u09AD\u09BE\u0987",
          "\u0997\u09C1\u09A1 \u09A8\u09BE\u0987\u099F \u0986\u09AA\u09C1",
          "\u09B6\u09C1\u09AD \u09B0\u09BE\u09A4\u09CD\u09B0\u09BF \u09AC\u09A8\u09CD\u09A7\u09C1",
          "\u0998\u09C1\u09AE\u09BE\u0993 \u09AD\u09BE\u09B2\u09CB \u0995\u09B0\u09C7"
        ]
      ],
      [
        "farewell-en",
        2,
        [
          "Allah Hafez",
          "Allah Hafiz",
          "Allah Hafej",
          "Allahafez",
          "Allah Hafezz",
          "Khoda Hafez",
          "Take care",
          "Bye",
          "Goodbye",
          "See you",
          "Bhalo theko",
          "Valo theko",
          "Valo thaiko"
        ]
      ],
      [
        "farewell-bn",
        2,
        [
          "\u0986\u09B2\u09CD\u09B2\u09BE\u09B9 \u09B9\u09BE\u09AB\u09C7\u099C",
          "\u0986\u09B2\u09CD\u09B2\u09BE\u09B9 \u09B9\u09BE\u09AB\u09BF\u099C",
          "\u0986\u09B2\u09CD\u09B2\u09BE\u09B9\u09CD \u09B9\u09BE\u09AB\u09C7\u099C",
          "\u0996\u09CB\u09A6\u09BE \u09B9\u09BE\u09AB\u09C7\u099C",
          "\u09AD\u09BE\u09B2\u09CB \u09A5\u09C7\u0995\u09CB",
          "\u09AD\u09BE\u09B2 \u09A5\u09C7\u0995\u09CB",
          "\u09AD\u09BE\u09B2\u09CB \u09A5\u09BE\u0995\u09AC\u09C7\u09A8",
          "\u09AC\u09BF\u09A6\u09BE\u09AF\u09BC",
          "\u0986\u09AC\u09BE\u09B0 \u0995\u09A5\u09BE \u09B9\u09AC\u09C7",
          "\u09B8\u09BE\u09AC\u09A7\u09BE\u09A8\u09C7 \u09A5\u09C7\u0995\u09CB"
        ]
      ],
      [
        "how-are-you-bn",
        3,
        [
          "\u0995\u09C7\u09AE\u09A8 \u0986\u099B\u09CB",
          "\u0995\u09C7\u09AE\u09A8 \u0986\u099B",
          "\u0995\u09C7\u09AE\u09A8 \u0986\u099B\u09C7\u09A8",
          "\u0995\u09C7\u09AE\u09A8 \u0986\u099B\u09CB \u09A4\u09C1\u09AE\u09BF",
          "\u09A4\u09C1\u09AE\u09BF \u0995\u09C7\u09AE\u09A8 \u0986\u099B\u09CB",
          "\u09AD\u09BE\u09B2\u09CB \u0986\u099B\u09CB",
          "\u0995\u09BF \u0996\u09AC\u09B0",
          "\u0995\u09C0 \u0996\u09AC\u09B0",
          "\u09B8\u09AC \u09AD\u09BE\u09B2\u09CB",
          "\u0995\u09C7\u09AE\u09A8 \u0986\u099B\u09C7\u09A8 \u0986\u09AA\u09A8\u09BF"
        ]
      ],
      [
        "how-are-you-en",
        3,
        [
          "Kemon acho",
          "Kemon aso",
          "Kmn acho",
          "Kmn aso",
          "Kemon achen",
          "Kmn asen",
          "Ki obostha",
          "Ki khobor",
          "Kemon acho tumi",
          "Bhalo acho"
        ]
      ],
      [
        "what-doing-bn",
        3,
        [
          "\u0995\u09BF \u0995\u09B0\u09CB",
          "\u0995\u09C0 \u0995\u09B0\u09CB",
          "\u0995\u09BF \u0995\u09B0",
          "\u0995\u09BF \u0995\u09B0\u099B\u09CB",
          "\u0995\u09C0 \u0995\u09B0\u099B\u09CB",
          "\u0995\u09BF \u0995\u09B0\u09A4\u09C7\u099B\u09CB",
          "\u0995\u09C0 \u0995\u09B0\u09A4\u09C7\u099B\u09CB",
          "\u098F\u0996\u09A8 \u0995\u09BF \u0995\u09B0\u09CB",
          "\u0995\u09BF \u0996\u09AC\u09B0 \u09A4\u09CB\u09AE\u09BE\u09B0",
          "\u09AC\u09CD\u09AF\u09B8\u09CD\u09A4 \u09A8\u09BE\u0995\u09BF"
        ]
      ],
      [
        "what-doing-en",
        3,
        [
          "Ki koro",
          "Ki koros",
          "Ki korcho",
          "Ki korteso",
          "Ki krtaso",
          "Ekhon ki koro",
          "Ki khobor tomar",
          "Busy naki",
          "Ki koro tumi",
          "Ki korteso ekhon"
        ]
      ],
      [
        "thanks",
        4,
        [
          "Thanks",
          "Thank You",
          "Thankyou",
          "Thnx",
          "Tnx",
          "\u09A7\u09A8\u09CD\u09AF\u09AC\u09BE\u09A6",
          "\u0985\u09A8\u09C7\u0995 \u09A7\u09A8\u09CD\u09AF\u09AC\u09BE\u09A6",
          "\u09A5\u09CD\u09AF\u09BE\u0982\u0995\u09B8",
          "\u09A5\u09CD\u09AF\u09BE\u0982\u0995 \u0987\u0989",
          "Thank u"
        ]
      ],
      [
        "introduction-en",
        4,
        [
          "My name is",
          "I am",
          "This is",
          "Nice to meet you",
          "Pleased to meet you",
          "Where are you from",
          "Can we talk",
          "May I know you",
          "Who are you",
          "Introduce yourself"
        ]
      ],
      [
        "introduction-bn",
        4,
        [
          "\u0986\u09AE\u09BE\u09B0 \u09A8\u09BE\u09AE",
          "\u0986\u09AE\u09BF",
          "\u09AA\u09B0\u09BF\u099A\u09AF\u09BC \u09A6\u09BE\u0993",
          "\u09A4\u09CB\u09AE\u09BE\u09B0 \u09A8\u09BE\u09AE \u0995\u09BF",
          "\u0986\u09AA\u09A8\u09BE\u09B0 \u09A8\u09BE\u09AE \u0995\u09BF",
          "\u0995\u09CB\u09A5\u09BE\u09AF\u09BC \u09A5\u09BE\u0995\u09CB",
          "\u0995\u09CB\u09A5\u09BE\u09DF \u09A5\u09BE\u0995\u09C7\u09A8",
          "\u09AA\u09B0\u09BF\u099A\u09BF\u09A4 \u09B9\u0987",
          "\u0995\u09A5\u09BE \u09AC\u09B2\u09BE \u09AF\u09BE\u09AC\u09C7",
          "\u09A4\u09C1\u09AE\u09BF \u0995\u09C7"
        ]
      ],
      [
        "education",
        5,
        [
          "Which class",
          "\u0995\u09CB\u09A8 \u0995\u09CD\u09B2\u09BE\u09B8\u09C7",
          "\u0995\u09CB\u09A8 \u0995\u09B2\u09C7\u099C\u09C7",
          "\u0995\u09CB\u09A8 \u09AC\u09BF\u09B6\u09CD\u09AC\u09AC\u09BF\u09A6\u09CD\u09AF\u09BE\u09B2\u09AF\u09BC\u09C7",
          "\u09AA\u09A1\u09BC\u09BE\u09B6\u09CB\u09A8\u09BE \u0995\u09C7\u09AE\u09A8",
          "Study",
          "University",
          "College",
          "School",
          "Exam"
        ]
      ],
      [
        "friendly-bn",
        5,
        [
          "\u09AC\u09A8\u09CD\u09A7\u09C1 \u09B9\u09AC\u09C7",
          "\u09AB\u09CD\u09B0\u09C7\u09A8\u09CD\u09A1 \u09B9\u09AC\u09C7",
          "\u09AC\u09A8\u09CD\u09A7\u09C1 \u09B9\u09BF\u09B8\u09C7\u09AC\u09C7",
          "\u0995\u09A5\u09BE \u09AC\u09B2\u09AC\u09CB",
          "\u0995\u09A5\u09BE \u09AC\u09B2\u09AC",
          "\u0986\u09A1\u09CD\u09A1\u09BE \u09A6\u09BF\u09AC\u09CB",
          "\u0997\u09B2\u09CD\u09AA \u0995\u09B0\u09BF",
          "\u099A\u09C7\u09A8\u09BE \u09AF\u09BE\u09AF\u09BC",
          "\u09A4\u09CB\u09AE\u09BE\u0995\u09C7 \u099A\u09BF\u09A8\u09BF",
          "\u09AB\u09CD\u09B0\u09C7\u09A8\u09CD\u09A1 \u09B0\u09BF\u0995\u09C1\u09AF\u09BC\u09C7\u09B8\u09CD\u099F"
        ]
      ],
      [
        "friendly-en",
        5,
        [
          "Be friends",
          "Can we be friends",
          "Lets talk",
          "Let us talk",
          "Chat with me",
          "Do you know me",
          "Friend request",
          "Talk later",
          "Stay in touch",
          "Nice talking to you"
        ]
      ],
      [
        "variants",
        5,
        [
          "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1 \u0986\u09B2\u09BE\u0987\u0995\u09AE",
          "\u0986\u09B8\u09B8\u09BE\u09B2\u09BE\u09AE\u09C1 \u0986\u09B2\u09BE\u09AF\u09BC\u0995\u09C1\u09AE",
          "Assalamu Alaikom",
          "Assalamualikum",
          "Assalamualaikumm",
          "Assalamu Walaikum",
          "Assalamualaekum",
          "Assalamualaykum",
          "Salam",
          "Walaikumassalam",
          "\u0997\u09C1\u09A1 \u09AE\u09B0\u09CD\u09A8\u09BF\u0982\u0997",
          "\u09B8\u0995\u09BE\u09B2",
          "Gud mrng",
          "Good mrng",
          "GM",
          "\u09B6\u09C1\u09AD\u09B0\u09BE\u09A4\u09CD\u09B0\u09BF",
          "\u0998\u09C1\u09AE\u09BE\u0993",
          "\u0998\u09C1\u09AE\u09BE\u09AC\u09CB",
          "\u0998\u09C1\u09AE\u09BE\u0987",
          "Good n8",
          "Gud n8",
          "Gn",
          "Ghumao",
          "Ghumabo",
          "Ghumai",
          "\u0986\u09B2\u09CD\u09B2\u09BE\u09B9\u09BE\u09AB\u09C7\u099C",
          "\u0986\u09B2\u09CD\u09B2\u09BE\u09B9 \u09B9\u09BE\u09AB\u09C7\u09AF",
          "\u0986\u09B2\u09CD\u09B2\u09BE\u09B9\u09BE\u09AB\u09BF\u099C",
          "Allah Hafeez",
          "Allah Hafees",
          "Byee",
          "\u0995\u09BF \u0995\u09B0\u09C7\u09A8",
          "\u0996\u09BE\u0987\u099B\u09CB",
          "\u0996\u09C7\u09AF\u09BC\u09C7\u099B\u09CB",
          "\u0986\u099B\u09CB",
          "\u09B6\u09C1\u09A8\u09CB",
          "\u098F\u0987",
          "\u0986\u099A\u09CD\u099B\u09BE",
          "\u09B9\u09C1\u09AE",
          "\u099C\u09BF",
          "\u09B9\u09CD\u09AF\u09BE\u0981",
          "Hlw",
          "Ki koro?",
          "Ki koren",
          "Ki kro",
          "Khaiso",
          "Khaicho",
          "Kheyecho",
          "Acho",
          "Aso",
          "Accha",
          "Acha",
          "Hmm",
          "Hum",
          "Ji",
          "Okay",
          "Okk"
        ]
      ]
    ].map(([id, tier, phrases]) => Object.freeze({ id, tier, phrases: Object.freeze(phrases) }))
  );
  function normalizeText(value) {
    return String(value ?? "").normalize("NFC").replace(/\s+/gu, " ").trim().toLocaleLowerCase();
  }
  function createSearchPlan(mode = SEARCH_MODES.EXHAUSTIVE, customKeywords = [], enabledCategories = [], disabledKeywords = []) {
    const selectedMode = Object.values(SEARCH_MODES).includes(mode) ? mode : SEARCH_MODES.SMART;
    const categorySet = new Set(Array.isArray(enabledCategories) ? enabledCategories.map(String) : []);
    const selectedGroups = KEYWORD_GROUPS.filter(
      (group) => !categorySet.size || categorySet.has(group.id)
    );
    const seen = new Set(disabledKeywords.map(normalizeText));
    const add = (value, tier, group) => {
      const normalized = normalizeText(value);
      if (normalized.length < 2 || seen.has(normalized)) return null;
      seen.add(normalized);
      return { value: String(value).trim(), normalized, tier, group, custom: group === "custom" };
    };
    const entries = [];
    for (const value of Array.isArray(customKeywords) ? customKeywords : []) {
      const entry = add(value, 0, "custom");
      if (entry) entries.push(entry);
    }
    const groups = selectedMode === SEARCH_MODES.QUICK ? selectedGroups.filter((group) => group.tier <= 2) : [SEARCH_MODES.EXHAUSTIVE, SEARCH_MODES.TARGET_DATE, SEARCH_MODES.DEEP].includes(selectedMode) ? selectedGroups : selectedGroups.filter((group) => group.tier <= 4);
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
    return selectedMode === SEARCH_MODES.DEEP ? entries.filter((x) => x.group !== "variants") : entries;
  }

  // browser/messenger/traverse.js
  function searchRoot(input) {
    if (!input) return null;
    let fallback = input.parentElement;
    for (let p = input.parentElement; p && p !== input.ownerDocument?.body; p = p.parentElement) {
      if (p.querySelector("[role=log],[role=grid],nav,[role=navigation],[contenteditable=true]")) break;
      if (p.matches("aside,[role=complementary],[role=dialog]")) return p;
      if (p.querySelector("[role=status],[aria-live]")) {
        fallback = p;
        if (p.querySelector("[role=button] abbr,[role=button] [role=heading],[role=button] h3")) return p;
      }
    }
    return fallback;
  }
  var marks = "[role=status],[aria-live],[aria-posinset],button[aria-label],[role=button][aria-label]";
  function capture(root) {
    const seen = /* @__PURE__ */ new WeakMap();
    for (const e of root?.querySelectorAll(
      marks + ",abbr,[role=button] [role=heading],[role=button] h3"
    ) || [])
      seen.set(e, normalizeText(e.textContent));
    return seen;
  }
  function inspect(adapter, word) {
    const input = adapter.findSearchInput(), root = searchRoot(input);
    if (!root || normalizeText(input.value) !== normalizeText(word)) return { missing: true };
    const fresh = (e) => {
      if (adapter.prior?.get(e) === normalizeText(e.textContent)) return false;
      adapter.prior?.delete(e);
      return true;
    };
    const busy = root.matches("[aria-busy=true]") || [...root.querySelectorAll("[aria-busy=true],[role=progressbar]")].some((e) => adapter.isVisible(e));
    const info = [...root.querySelectorAll(marks)].filter(
      (e) => adapter.isVisible(e) && !e.closest("[role=log],[role=grid],nav,[contenteditable]")
    );
    const labels = info.filter((e) => e.matches("[role=status],[aria-live]") && fresh(e)).map((e) => normalizeText(e.textContent).replace(/[০-৯]/g, (x) => String("\u09E6\u09E7\u09E8\u09E9\u09EA\u09EB\u09EC\u09ED\u09EE\u09EF".indexOf(x))));
    const position = labels.map((x) => x.match(/^(\d+)\s*(?:of|\/|এর মধ্যে)\s*(\d+)$/)).find(Boolean);
    const count = labels.map((x) => x.match(/^([\d,]+) results?$/)).find(Boolean);
    const older = info.find(
      (e) => e.matches("button,[role=button]") && /^(older results?|previous result|previous match|আগের ফল)$/i.test(
        e.getAttribute("aria-label") || ""
      )
    );
    return {
      root,
      busy,
      older,
      index: Number(position?.[1]),
      total: Number(position?.[2] ?? count?.[1].replaceAll(",", "")),
      zero: labels.some(
        (x) => /^(no (?:results|messages|matches)(?: found)?|0 results|কোনো ফলাফল পাওয়া যায়নি)[.!।]?$/.test(x)
      ),
      end: labels.some(
        (x) => /^(end of results|no more results|all results loaded|আর কোনো ফল নেই)[.!।]?$/.test(x)
      )
    };
  }
  var disabled = (e) => e && (e.disabled || e.getAttribute?.("aria-disabled") === "true");
  async function traverse(a2, word, ctx, progress) {
    a2.lastLoadStatus = "STALLED";
    const route = a2.currentConversationKey();
    const saved = a2.pending?.word === word && a2.pending.route === route ? a2.pending : { route, word, seen: /* @__PURE__ */ new Set() };
    a2.pending = saved;
    const seen = saved.seen;
    const visited = /* @__PURE__ */ new Set();
    let best = saved.best ?? null, prior = "", idle = 0, confirm = 0, previousIndex = 0, lastTime = Infinity, direction = 0, observer, root, revision = 0, clicked = false;
    const check = () => {
      ctx.throwIfCancelled();
      if (!a2.isSameConversation(route)) throw Error("Conversation changed");
    };
    const emit = (state2, visible = 0) => progress?.({ state: state2, visible, discovered: Math.max(visible, seen.size) });
    const score = (t) => a2.target ? Math.abs(t - a2.target) : t;
    try {
      for (let pass = 0; pass < 1e5; pass++) {
        check();
        const ui = a2.document ? inspect(a2, word) : a2.inspect?.() ?? {};
        if (ui.root !== root) {
          observer?.disconnect();
          root = ui.root;
          confirm = 0;
          if (root && a2.window.MutationObserver) {
            observer = new a2.window.MutationObserver(() => revision++);
            observer.observe(root, { childList: true, subtree: true, characterData: true });
          }
        }
        const rows2 = ui.missing ? [] : a2.resultRows(word);
        const pane2 = rows2.length ? a2.resultPane(rows2.at(-1)) : null;
        let changed = false;
        if (!ui.busy && !ui.missing) {
          for (const row of rows2) {
            const fingerprint = a2.rowFingerprint(row), t = a2.rowEvidence(row)?.timestamp;
            if (!seen.has(fingerprint)) {
              seen.add(fingerprint);
              changed = true;
            }
            if (Number.isFinite(t) && (!best || score(t) < score(best.time)))
              best = { time: t, offset: pane2?.scrollTop ?? 0, fingerprint };
          }
          if (rows2.length && changed) emit("RESULTS_AVAILABLE", rows2.length);
          if (rows2.length) emit("READING_RESULTS", rows2.length);
        }
        if (changed) emit("VERIFYING_PROGRESS", rows2.length);
        const sig = [
          ui.index,
          ui.total,
          ui.busy,
          ui.zero,
          ui.end,
          pane2?.scrollTop,
          pane2?.scrollHeight,
          rows2.length,
          revision
        ].join("|");
        const stable = sig === prior && !changed;
        prior = sig;
        idle = changed ? 0 : idle + 1;
        if (idle > 65 || seen.size > 2e5) break;
        if (ui.busy || ui.missing) {
          emit("WAITING_FOR_MUTATION");
          confirm = 0;
        } else if (!rows2.length && ui.zero && !seen.size) {
          if (++confirm >= 3 && stable) {
            a2.lastLoadStatus = "NO_RESULTS";
            emit("NO_RESULTS");
            return [];
          }
        } else if (!rows2.length && ui.older && ui.index > 0 && ui.index <= ui.total) {
          const match = a2.visibleTimestampEvidence(word).find((x) => x.exactMatch && x.evidence.precision >= 3);
          if (match && stable && (!clicked || ui.index !== previousIndex)) {
            const time = match.evidence.timestamp;
            if (previousIndex) {
              const delta = ui.index - previousIndex;
              if (Math.abs(delta) !== 1 || direction && direction !== delta || time > lastTime) break;
              direction = delta;
            }
            previousIndex = ui.index;
            lastTime = time;
            clicked = false;
            const fingerprint = "position:" + ui.index + ":" + time;
            if (visited.has(ui.index)) break;
            visited.add(ui.index);
            seen.add(fingerprint);
            idle = 0;
            if (!best || score(time) <= score(best.time))
              best = { time, fingerprint, nav: true, evidence: match.evidence };
            if (disabled(ui.older) || visited.size === ui.total) {
              if (visited.size === ui.total) {
                a2.lastLoadStatus = "EXHAUSTED";
                return [best];
              }
              break;
            }
            check();
            ui.older.click();
            clicked = true;
          }
        } else if (rows2.length) {
          const atEnd = !pane2 || pane2.scrollTop + pane2.clientHeight >= pane2.scrollHeight - 2;
          const proved = ui.total > 0 ? rows2.length === ui.total && new Set(rows2).size === rows2.length || seen.size === ui.total : ui.end || disabled(ui.older);
          if (atEnd && proved && stable) {
            emit("VERIFYING_EXHAUSTION");
            confirm++;
            if (confirm >= 3) {
              a2.lastLoadStatus = "EXHAUSTED";
              break;
            }
          } else confirm = 0;
          if (!atEnd && !ui.busy) {
            check();
            emit("LOADING_OLDER_RESULTS");
            pane2.scrollTop = Math.min(
              pane2.scrollHeight,
              pane2.scrollTop + Math.max(1, pane2.clientHeight * 0.75)
            );
            if (!stable) idle = 0;
          }
        } else {
          confirm = 0;
          emit("WAITING_FOR_INITIAL_RESULTS");
        }
        await ctx.wait(Math.min(1200, 200 + idle * 65));
      }
      check();
      const rows = a2.resultRows(word);
      if (!best || rows.some((r) => a2.rowFingerprint(r) === best.fingerprint)) return rows;
      const pane = rows.length && a2.resultPane(rows.at(-1));
      if (pane) {
        pane.scrollTop = best.offset;
        for (let i = 0; i < 10; i++) {
          await ctx.wait(250);
          check();
          const current = a2.resultRows(word);
          if (current.some((r) => a2.rowFingerprint(r) === best.fingerprint)) return current;
        }
      }
      a2.lastLoadStatus = "STALLED";
      return [];
    } finally {
      observer?.disconnect();
      if (a2.lastLoadStatus === "STALLED") saved.best = best;
      else a2.pending = null;
    }
  }

  // browser/core/date-evidence.js
  var PRECISION = Object.freeze({
    UNKNOWN: 0,
    RELATIVE: 1,
    ESTIMATED: 2,
    VERIFIED_DATE: 3,
    EXACT: 4
  });
  var ENGLISH_MONTHS = Object.freeze({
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
    december: 11
  });
  var BENGALI_MONTHS = Object.freeze({
    \u099C\u09BE\u09A8\u09C1\u09AF\u09BC\u09BE\u09B0\u09BF: 0,
    \u099C\u09BE\u09A8\u09C1\u09DF\u09BE\u09B0\u09BF: 0,
    \u09AB\u09C7\u09AC\u09CD\u09B0\u09C1\u09AF\u09BC\u09BE\u09B0\u09BF: 1,
    \u09AB\u09C7\u09AC\u09CD\u09B0\u09C1\u09DF\u09BE\u09B0\u09BF: 1,
    \u09AE\u09BE\u09B0\u09CD\u099A: 2,
    \u098F\u09AA\u09CD\u09B0\u09BF\u09B2: 3,
    \u09AE\u09C7: 4,
    \u099C\u09C1\u09A8: 5,
    \u099C\u09C1\u09B2\u09BE\u0987: 6,
    \u0986\u0997\u09B8\u09CD\u099F: 7,
    \u09B8\u09C7\u09AA\u09CD\u099F\u09C7\u09AE\u09CD\u09AC\u09B0: 8,
    \u0985\u0995\u09CD\u099F\u09CB\u09AC\u09B0: 9,
    \u09A8\u09AD\u09C7\u09AE\u09CD\u09AC\u09B0: 10,
    \u09A1\u09BF\u09B8\u09C7\u09AE\u09CD\u09AC\u09B0: 11
  });
  var BENGALI_DIGITS = Object.freeze({
    "\u09E6": "0",
    "\u09E7": "1",
    "\u09E8": "2",
    "\u09E9": "3",
    "\u09EA": "4",
    "\u09EB": "5",
    "\u09EC": "6",
    "\u09ED": "7",
    "\u09EE": "8",
    "\u09EF": "9"
  });
  var WEEKDAYS = Object.freeze({
    sunday: 0,
    monday: 1,
    tuesday: 2,
    wednesday: 3,
    thursday: 4,
    friday: 5,
    saturday: 6
  });
  var SHORT_MONTHS = Object.freeze({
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
    dec: 11
  });
  function bengaliDigitsToAscii(value) {
    return String(value ?? "").replace(/[০-৯]/gu, (digit) => BENGALI_DIGITS[digit]);
  }
  function validDate(year, month, day, hour = 0, minute = 0) {
    const date = new Date(year, month, day, hour, minute, 0, 0);
    return date.getFullYear() === year && date.getMonth() === month && date.getDate() === day && date.getHours() === hour && date.getMinutes() === minute ? date : null;
  }
  function makeEvidence(date, precision, source, bounds = {}) {
    if (!date || Number.isNaN(date.getTime())) return null;
    const timestamp = date.getTime();
    return {
      timestamp,
      precision,
      confidence: Object.keys(PRECISION).find((key) => PRECISION[key] === precision) || "UNKNOWN",
      source,
      lowerBound: bounds.lowerBound ?? timestamp,
      upperBound: bounds.upperBound ?? timestamp
    };
  }
  function dateEvidence(date, source) {
    if (!date) return null;
    const lowerBound = new Date(date.getFullYear(), date.getMonth(), date.getDate()).getTime();
    return makeEvidence(new Date(lowerBound), PRECISION.VERIFIED_DATE, source, {
      lowerBound,
      upperBound: new Date(lowerBound).setHours(23, 59, 59, 999)
    });
  }
  function unknownEvidence(source, reason) {
    return {
      timestamp: null,
      precision: PRECISION.UNKNOWN,
      confidence: "UNKNOWN",
      source,
      reason,
      lowerBound: null,
      upperBound: null
    };
  }
  function parseTime(hourText, minuteText, meridiem) {
    const hour = Number(hourText);
    const minute = Number(minuteText);
    if (!Number.isInteger(hour) || !Number.isInteger(minute) || minute > 59 || hour < 0) return null;
    if (meridiem) {
      if (hour < 1 || hour > 12) return null;
      return [hour % 12 + (meridiem.toLowerCase() === "pm" ? 12 : 0), minute];
    }
    return hour <= 23 ? [hour, minute] : null;
  }
  function absoluteEvidence(year, month, day, time, source) {
    const date = validDate(
      Number(year),
      Number(month),
      Number(day),
      time ? time[0] : 0,
      time ? time[1] : 0
    );
    return time ? makeEvidence(date, PRECISION.EXACT, source) : dateEvidence(date, source);
  }
  function calendarShift(now, amount, unit) {
    const value = new Date(now.getTime());
    if (unit === "month" || unit === "year") {
      const months = unit === "month" ? amount : amount * 12;
      const originalDay = value.getDate();
      value.setDate(1);
      value.setMonth(value.getMonth() - months);
      const daysInTargetMonth = new Date(value.getFullYear(), value.getMonth() + 1, 0).getDate();
      value.setDate(Math.min(originalDay, daysInTargetMonth));
      return value;
    }
    const milliseconds = { minute: 6e4, hour: 36e5, day: 864e5, week: 6048e5 }[unit];
    return new Date(value.getTime() - amount * milliseconds);
  }
  function relativeEvidence(now, amount, unit, source) {
    const estimate = calendarShift(now, amount, unit);
    const slack = unit === "minute" ? 6e4 : unit === "hour" ? 36e5 : unit === "day" ? 864e5 : unit === "week" ? 6048e5 : unit === "month" ? 26784e5 : 316224e5;
    return makeEvidence(estimate, PRECISION.RELATIVE, source, {
      lowerBound: estimate.getTime() - slack,
      upperBound: estimate.getTime() + slack
    });
  }
  function parseRelative(text, now, source) {
    const english = text.match(
      /^(\d+)\s*(minute|min|m|hour|hr|h|day|d|week|w|month|mo|year|y)s?\s*(?:ago)?$/u
    );
    if (english) {
      const aliases = {
        minute: "minute",
        min: "minute",
        m: "minute",
        hour: "hour",
        hr: "hour",
        h: "hour",
        day: "day",
        d: "day",
        week: "week",
        w: "week",
        month: "month",
        mo: "month",
        year: "year",
        y: "year"
      };
      return relativeEvidence(now, Number(english[1]), aliases[english[2]], source);
    }
    const bengali = text.match(/^(\d+)\s*(মিনিট|ঘণ্টা|ঘন্টা|দিন|সপ্তাহ|মাস|বছর)\s*(?:আগে)?$/u);
    if (bengali) {
      const aliases = {
        \u09AE\u09BF\u09A8\u09BF\u099F: "minute",
        \u0998\u09A3\u09CD\u099F\u09BE: "hour",
        \u0998\u09A8\u09CD\u099F\u09BE: "hour",
        \u09A6\u09BF\u09A8: "day",
        \u09B8\u09AA\u09CD\u09A4\u09BE\u09B9: "week",
        \u09AE\u09BE\u09B8: "month",
        \u09AC\u099B\u09B0: "year"
      };
      return relativeEvidence(now, Number(bengali[1]), aliases[bengali[2]], source);
    }
    return null;
  }
  function parseTimestampEvidence(raw, { now = /* @__PURE__ */ new Date(), source = "unknown" } = {}) {
    const reference = new Date(now);
    if (Number.isNaN(reference.getTime())) throw new TypeError("now must be a valid date");
    const original = bengaliDigitsToAscii(raw).normalize("NFC").trim();
    const text = normalizeText(original);
    if (!text) return null;
    if (/\s+(?:asia\/dhaka|bdt|বাংলাদেশ সময়)$/u.test(text)) {
      const plain = text.replace(/\s+(?:asia\/dhaka|bdt|বাংলাদেশ সময়)$/u, "");
      const value = parseTimestampEvidence(plain, { now, source });
      if (!value || value.precision < 3) return value;
      const date = new Date(value.timestamp);
      const timestamp = Date.UTC(
        date.getFullYear(),
        date.getMonth(),
        date.getDate(),
        date.getHours() - 6,
        date.getMinutes()
      );
      return {
        ...value,
        timestamp,
        lowerBound: timestamp,
        upperBound: timestamp + (value.precision === 3 ? 86399999 : 0),
        zone: "Asia/Dhaka"
      };
    }
    let match = text.match(
      /message sent\s+(january|february|march|april|may|june|july|august|september|october|november|december)\s+(\d{1,2}),\s*(\d{4}),\s*(\d{1,2}):(\d{2})\s*(am|pm)/u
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
      return match[4] && !time ? null : absoluteEvidence(match[1], Number(match[2]) - 1, match[3], time, source);
    }
    match = text.match(
      /(january|february|march|april|may|june|july|august|september|october|november|december)\s+(\d{1,2}),?\s+(\d{4})(?:,?\s*(?:at\s*)?(\d{1,2}):(\d{2})\s*(am|pm)?)?/u
    );
    if (match) {
      const time = match[4] ? parseTime(match[4], match[5], match[6]) : null;
      return match[4] && !time ? null : absoluteEvidence(match[3], ENGLISH_MONTHS[match[1]], match[2], time, source);
    }
    match = text.match(
      /(\d{1,2})\s+(january|february|march|april|may|june|july|august|september|october|november|december)\s+(\d{4})(?:\s+(\d{1,2}):(\d{2})\s*(am|pm)?)?/u
    );
    if (match) {
      const time = match[4] ? parseTime(match[4], match[5], match[6]) : null;
      return match[4] && !time ? null : absoluteEvidence(match[3], ENGLISH_MONTHS[match[2]], match[1], time, source);
    }
    match = text.match(
      /(\d{1,2})\s+(জানুয়ারি|জানুয়ারি|ফেব্রুয়ারি|ফেব্রুয়ারি|মার্চ|এপ্রিল|মে|জুন|জুলাই|আগস্ট|সেপ্টেম্বর|অক্টোবর|নভেম্বর|ডিসেম্বর)\s+(\d{4})(?:\s+(\d{1,2}):(\d{2})\s*(am|pm)?)?/u
    );
    if (match) {
      const time = match[4] ? parseTime(match[4], match[5], match[6]) : null;
      return match[4] && !time ? null : absoluteEvidence(match[3], BENGALI_MONTHS[match[2]], match[1], time, source);
    }
    match = text.match(
      /\b(jan|feb|mar|apr|may|jun|jul|aug|sep|sept|oct|nov|dec)\.?\s+(\d{1,2})(?:\s+(\d{1,2}):(\d{2})\s*(am|pm)?)?\b/u
    );
    if (match) {
      const key = match[1] === "sept" ? "sep" : match[1];
      const time = match[3] ? parseTime(match[3], match[4], match[5]) : null;
      if (match[3] && !time) return null;
      const month = SHORT_MONTHS[key], day = Number(match[2]);
      if (!validDate(2e3, month, day)) return null;
      return { ...unknownEvidence(source, "missing-year"), month, day, time };
    }
    match = text.match(/(\d{1,2})\/(\d{1,2})\/(\d{4})/u);
    if (match) {
      const first = Number(match[1]);
      const second = Number(match[2]);
      if (first > 12 && second <= 12) return absoluteEvidence(match[3], second - 1, first, null, source);
      if (second > 12 && first <= 12) return absoluteEvidence(match[3], first - 1, second, null, source);
      return unknownEvidence(source, "ambiguous-numeric-date");
    }
    const startToday = new Date(reference.getFullYear(), reference.getMonth(), reference.getDate());
    if (["today", "\u0986\u099C"].includes(text)) return dateEvidence(startToday, source);
    if (["yesterday", "\u0997\u09A4\u0995\u09BE\u09B2"].includes(text))
      return dateEvidence(new Date(new Date(startToday).setDate(startToday.getDate() - 1)), source);
    if (["day before yesterday", "\u09AA\u09B0\u09B6\u09C1"].includes(text))
      return dateEvidence(new Date(startToday.getTime() - 1728e5), source);
    if (Object.hasOwn(WEEKDAYS, text))
      return dateEvidence(
        new Date(startToday.getTime() - (reference.getDay() - WEEKDAYS[text] + 7) % 7 * 864e5),
        source
      );
    return parseRelative(text, reference, source);
  }

  // browser/messenger/adapter.js
  var SEARCH_SELECTORS = [
    'input[placeholder="Search in conversation"]',
    'input[aria-label="Search in conversation"]',
    'input[placeholder="\u0995\u09A5\u09CB\u09AA\u0995\u09A5\u09A8\u09C7 \u0985\u09A8\u09C1\u09B8\u09A8\u09CD\u09A7\u09BE\u09A8 \u0995\u09B0\u09C1\u09A8"],input[aria-label="\u0995\u09A5\u09CB\u09AA\u0995\u09A5\u09A8\u09C7 \u0985\u09A8\u09C1\u09B8\u09A8\u09CD\u09A7\u09BE\u09A8 \u0995\u09B0\u09C1\u09A8"]'
  ];
  var labelledMessage = '[aria-label*="Message sent"], [aria-label*="\u09AE\u09C7\u09B8\u09C7\u099C \u09AA\u09BE\u09A0\u09BE\u09A8\u09CB"]';
  var MESSAGE_LABEL = labelledMessage + ",time[datetime]";
  var messageMarker = MESSAGE_LABEL + ",[data-message-id]";
  var noticeExclude = messageMarker + ",blockquote,[data-quoted-message],[role=article],[aria-hidden=true],[hidden],aside,nav,[role=navigation],[contenteditable],input,textarea,select,[role=textbox],script,style";
  var excludeNoticeNode = (node) => {
    if (node.closest(noticeExclude)) return true;
    const row = node.closest("[role=row]");
    if (!row) return false;
    if (row.querySelector(labelledMessage + ",[data-message-id]")) return true;
    const alert = node.closest("[role=alert],[role=status],[role=note],[role=banner],button,[role=button]");
    return !!row.querySelector("time[datetime]") && !(alert && row.contains(alert));
  };
  var safeText = (element) => normalizeText(element?.innerText || element?.textContent || "");
  var rectangle = (element) => element.getBoundingClientRect();
  var MessengerAdapter = class {
    constructor(document = globalThis.document, window = globalThis.window) {
      this.document = document;
      this.window = window;
      this.lastLoadStatus = "STALLED";
    }
    all(selector2, root = this.document) {
      return [...root.querySelectorAll(selector2)];
    }
    makeCache() {
      return { styles: /* @__PURE__ */ new Map(), rects: /* @__PURE__ */ new Map(), vis: /* @__PURE__ */ new Map(), visBelow: /* @__PURE__ */ new Map() };
    }
    styleOf(el, cache) {
      if (!cache) return this.window.getComputedStyle(el);
      let s = cache.styles.get(el);
      if (!s) {
        s = this.window.getComputedStyle(el);
        cache.styles.set(el, s);
      }
      return s;
    }
    rectOf(el, cache) {
      if (!cache) return rectangle(el);
      let r = cache.rects.get(el);
      if (!r) {
        r = rectangle(el);
        cache.rects.set(el, r);
      }
      return r;
    }
    isVisible(element, allowBelowFold = false, cache = null) {
      if (!element?.isConnected) return false;
      const bucket = cache ? allowBelowFold ? cache.visBelow : cache.vis : null;
      if (bucket?.has(element)) return bucket.get(element);
      const box = this.rectOf(element, cache);
      const style = this.styleOf(element, cache);
      if (box.width <= 0 || box.height <= 0 || box.right <= 0 || box.left >= this.window.innerWidth || style.visibility !== "visible" || style.display === "none" || Number(style.opacity) === 0) {
        bucket?.set(element, false);
        return false;
      }
      const outside = box.bottom <= 0 || box.top >= this.window.innerHeight;
      if (outside && !allowBelowFold) {
        bucket?.set(element, false);
        return false;
      }
      let scrollable = false;
      let checkBox = box;
      for (let parent = element.parentElement; parent; parent = parent.parentElement) {
        const s = this.styleOf(parent, cache);
        if (Number(s.opacity) === 0) {
          bucket?.set(element, false);
          return false;
        }
        if (s.overflowX === "visible" && s.overflowY === "visible") continue;
        if (s.overflowX !== "visible" && parent.clientWidth === 0 || s.overflowY !== "visible" && parent.clientHeight === 0) {
          bucket?.set(element, false);
          return false;
        }
        const rect = this.rectOf(parent, cache);
        if (/^(hidden|clip)$/.test(s.overflowX) && (checkBox.left >= rect.right || checkBox.right <= rect.left)) {
          bucket?.set(element, false);
          return false;
        }
        if (/^(hidden|clip)$/.test(s.overflowY) && (checkBox.top >= rect.bottom || checkBox.bottom <= rect.top)) {
          bucket?.set(element, false);
          return false;
        }
        if (allowBelowFold && /^(auto|scroll)$/.test(s.overflowY) && parent.scrollHeight > parent.clientHeight) {
          scrollable = true;
          checkBox = { left: checkBox.left, right: checkBox.right, top: rect.top, bottom: rect.bottom };
        }
        if (allowBelowFold && parent.matches("[role=dialog],[role=alertdialog]")) break;
      }
      const ok = !outside || scrollable;
      bucket?.set(element, ok);
      return ok;
    }
    hasLayout(node, stopAt = null, cache = null) {
      if (!node?.isConnected || node.getClientRects().length === 0) return false;
      if (node.checkVisibility && !node.checkVisibility({ checkOpacity: true, checkVisibilityCSS: true })) return false;
      const box = this.rectOf(node, cache);
      if (box.width <= 0 || box.height <= 0) return false;
      for (let parent = node.parentElement; parent && parent !== stopAt; parent = parent.parentElement) {
        const s = this.styleOf(parent, cache);
        if (Number(s.opacity) === 0) return false;
        if (s.overflowX === "visible" && s.overflowY === "visible") continue;
        if (s.overflowX !== "visible" && parent.clientWidth === 0 || s.overflowY !== "visible" && parent.clientHeight === 0) return false;
        if (/^(hidden|clip)$/.test(s.overflowX) || /^(hidden|clip)$/.test(s.overflowY)) {
          const rect = this.rectOf(parent, cache);
          if (/^(hidden|clip)$/.test(s.overflowX) && (box.left >= rect.right || box.right <= rect.left)) return false;
          if (/^(hidden|clip)$/.test(s.overflowY) && (box.top >= rect.bottom || box.bottom <= rect.top)) return false;
        }
      }
      return true;
    }
    currentConversationKey() {
      return this.window.location.pathname.replace(/\/+$/u, "");
    }
    isSameConversation(key) {
      return Boolean(key) && this.currentConversationKey() === key;
    }
    transcript(cache = null) {
      return this.all('[role="log"], [role="grid"]').filter(
        (node) => !node.closest("nav,[role=navigation],aside") && (node.role === "log" || node.getAttribute("role") === "log" || node.querySelector(MESSAGE_LABEL)) && this.isVisible(node, false, cache) && this.rectOf(node, cache).width > 180 && this.rectOf(node, cache).height > 100
      ).sort((a2, b) => this.rectOf(b, cache).height - this.rectOf(a2, cache).height)[0] || null;
    }
    findSearchInput() {
      return SEARCH_SELECTORS.flatMap((selector2) => this.all(selector2)).find(
        (node) => this.isVisible(node) && ["search", "text"].includes(node.type) && !node.disabled && !node.readOnly && !node.closest(
          "[contenteditable],form,nav,[role=navigation],[role=log],[role=grid],[role=row]"
        )
      ) || null;
    }
    buttonByLabel(labels) {
      const expected = new Set(labels.map(normalizeText));
      return this.all('[role="button"], button').find(
        (node) => this.isVisible(node) && (!labels.includes("Search") || rectangle(node).left > this.window.innerWidth * 0.5) && !node.closest(
          '[role=grid],form,[contenteditable],[role="log"],nav,[role="navigation"],[role="row"]'
        ) && expected.has(normalizeText(node.getAttribute("aria-label") || node.innerText))
      ) || null;
    }
    async waitFor(find, context, attempts = 12, delay = 250) {
      for (let attempt = 0; attempt < attempts; attempt += 1) {
        context.throwIfCancelled();
        const value = find();
        if (value) return value;
        await context.wait(delay);
      }
      return null;
    }
    async prepareSearch(context, conversationKey) {
      if (!this.isSameConversation(conversationKey))
        throw new Error("Conversation changed before search could be opened.");
      if (this.findSearchInput()) return true;
      let search = this.buttonByLabel(["Search", "\u09B8\u09BE\u09B0\u09CD\u099A"]);
      if (!search) {
        const information = this.buttonByLabel(["Conversation information", "\u099A\u09CD\u09AF\u09BE\u099F\u09C7\u09B0 \u09A4\u09A5\u09CD\u09AF"]);
        if (!information) return false;
        context.throwIfCancelled();
        if (!this.isSameConversation(conversationKey))
          throw new Error("Conversation changed before opening search.");
        information.click();
        search = await this.waitFor(() => this.buttonByLabel(["Search", "\u09B8\u09BE\u09B0\u09CD\u099A"]), context);
      }
      if (!search) return false;
      context.throwIfCancelled();
      if (!this.isSameConversation(conversationKey))
        throw new Error("Conversation changed before opening search.");
      search.click();
      return Boolean(await this.waitFor(() => this.findSearchInput(), context));
    }
    setSearchValue(input, value, context, conversationKey) {
      context.throwIfCancelled();
      if (!this.isSameConversation(conversationKey))
        throw new Error("Conversation changed before search input.");
      if (input !== this.findSearchInput() || input.closest('[contenteditable="true"]'))
        throw new Error("Conversation search field was replaced.");
      input.focus({ preventScroll: true });
      const setter = Object.getOwnPropertyDescriptor(this.window.HTMLInputElement.prototype, "value")?.set;
      if (!setter) throw new Error("Unable to set the conversation search field.");
      const verify = () => {
        context.throwIfCancelled();
        if (!this.isSameConversation(conversationKey) || input !== this.findSearchInput())
          throw Error("Search changed");
      };
      verify();
      if (value) this.prior = capture(searchRoot(input));
      setter.call(input, value);
      input.dispatchEvent(new this.window.Event("input", { bubbles: true }));
      if (!value) return;
      verify();
      if (input.value !== value) throw Error("Search value changed");
      input.dispatchEvent(
        new this.window.KeyboardEvent("keydown", {
          key: "Enter",
          code: "Enter",
          bubbles: true,
          cancelable: true
        })
      );
      verify();
      if (input.value !== value) throw Error("Search value changed");
      input.dispatchEvent(
        new this.window.KeyboardEvent("keyup", {
          key: "Enter",
          code: "Enter",
          bubbles: true,
          cancelable: true
        })
      );
    }
    resultRows(keyword) {
      const field = this.findSearchInput();
      if (!field || normalizeText(field.value) !== normalizeText(keyword)) return [];
      const fieldBox = rectangle(field);
      const unique = /* @__PURE__ */ new Set();
      const root = searchRoot(field);
      const counted = Array.from(root.querySelectorAll("[role=status]")).some(
        (x) => this.isVisible(x) && /^\d[\d,]* results?$/i.test(x.textContent.trim())
      );
      for (const abbr of this.all(
        "abbr,[role=button] [role=heading],[role=button] h3",
        searchRoot(field)
      )) {
        if (this.prior?.get(abbr) === normalizeText(abbr.textContent)) continue;
        const row = abbr.closest('[role="button"]');
        if (!row || !abbr.matches("abbr") && !row.querySelector("[role=group],abbr") || row.closest("[role=grid],[role=log],nav,[role=navigation],a,form,[contenteditable]") || row.querySelector("input,button,a,[role=button]") || /^(send|call|delete|block|report)\b/i.test(row.getAttribute("aria-label") || ""))
          continue;
        const box = rectangle(row);
        const text = safeText(row);
        if (box.width < 105 || box.height < 24 || box.height > 240 || box.right < fieldBox.left || box.left > fieldBox.right || box.left < fieldBox.left - 150 || !text.includes(normalizeText(keyword)) && !(counted && row.querySelector("h3,[role=heading]") && row.querySelector("[role=group]")))
          continue;
        unique.add(row);
      }
      return [...unique].sort((a2, b) => rectangle(a2).top - rectangle(b).top);
    }
    rowEvidence(row) {
      if (row?.nav) return row.evidence;
      return parseTimestampEvidence(row?.querySelector("abbr")?.textContent || "", {
        source: "search-result-date"
      });
    }
    rowFingerprint(row) {
      if (row?.nav) return row.fingerprint;
      return `${row.getAttribute?.("data-message-id") ?? ""}|${safeText(row).slice(0, 180)}|${row.querySelector("abbr")?.textContent?.trim() || ""}`;
    }
    chooseOldestVisibleRow(rows) {
      const dated = rows.map((row) => ({ row, evidence: this.rowEvidence(row) })).filter((item) => Number.isFinite(item.evidence?.timestamp));
      if (dated.length)
        return dated.sort(
          (a2, b) => (this.target ? Math.abs(a2.evidence.timestamp - this.target) - Math.abs(b.evidence.timestamp - this.target) : a2.evidence.timestamp - b.evidence.timestamp) || rectangle(b.row).top - rectangle(a2.row).top
        )[0].row;
      return rows.length === 1 ? rows[0] : null;
    }
    scrollParent(element, reject = () => false) {
      for (let parent = element?.parentElement; parent && parent !== this.document.body; parent = parent.parentElement) {
        const style = this.window.getComputedStyle(parent);
        if (parent.clientHeight > 80 && parent.scrollHeight > parent.clientHeight + 1 && /auto|scroll/u.test(style.overflowY) && !reject(parent))
          return parent;
      }
      return null;
    }
    resultPane(row) {
      return this.scrollParent(
        row,
        (parent) => parent.contains(this.findSearchInput()) || Boolean(parent.querySelector('[role="log"]'))
      );
    }
    async loadResults(keyword, context, onProgress) {
      return traverse(this, keyword, context, onProgress);
    }
    closeSearch(context, key) {
      const input = this.findSearchInput();
      const close = searchRoot(input)?.querySelector(
        'button[aria-label="Close search"],[role=button][aria-label="Close search"]'
      );
      context.throwIfCancelled();
      if (this.isSameConversation(key) && close && this.isVisible(close)) close.click();
    }
    visibleTimestampEvidence(keyword = "") {
      const log = this.transcript();
      if (!log) return [];
      const bounds = rectangle(log);
      const word = normalizeText(keyword);
      const output = [];
      for (const node of this.all(MESSAGE_LABEL, log)) {
        const box = rectangle(node);
        if (box.height <= 0 || box.bottom <= bounds.top || box.top >= bounds.bottom) continue;
        const evidence = parseTimestampEvidence(
          node.getAttribute("datetime") || (node.getAttribute("aria-label") || "").split(/ by /i, 1)[0],
          { source: "message-accessibility-label" }
        );
        if (evidence?.precision >= 3 && Number.isFinite(evidence.timestamp))
          output.push({
            evidence,
            exactMatch: word ? safeText(
              node.matches("time") ? node.closest("[role=row],[data-message-id]") || node : node
            ).includes(word) || normalizeText(
              (node.getAttribute("aria-label") || "").match(
                /^(?:Enter,\s*)?Message sent [^\n]*? by [^:\n]+:\s*([\s\S]*)/i
              )?.[1] || ""
            ).includes(word) : false,
            distance: Math.abs((box.top + box.bottom - bounds.top - bounds.bottom) / 2)
          });
      }
      return output.sort((a2, b) => Number(b.exactMatch) - Number(a2.exactMatch) || a2.distance - b.distance);
    }
    async jumpToRow(keyword, row, context, expectedEvidence, conversationKey) {
      if (row.nav) {
        context.throwIfCancelled();
        if (!this.isSameConversation(conversationKey) || expectedEvidence && row.time !== expectedEvidence.timestamp)
          return null;
        const verified = this.visibleTimestampEvidence(keyword).find(
          (x) => x.exactMatch && x.evidence.timestamp === row.time
        );
        return verified ? { fingerprint: row.fingerprint, evidence: verified.evidence, exactMatch: true } : null;
      }
      if (!safeText(row).includes(normalizeText(keyword))) return null;
      const fingerprint = this.rowFingerprint(row);
      const matching = this.resultRows(keyword).filter(
        (item) => this.rowFingerprint(item) === fingerprint
      );
      const current = matching.includes(row) ? row : matching.length === 1 ? matching[0] : null;
      if (!current || !current.isConnected) return null;
      context.throwIfCancelled();
      if (!this.isSameConversation(conversationKey)) throw new Error("Conversation changed before jump.");
      current.scrollIntoView({ block: "nearest", behavior: "instant" });
      await context.wait(200);
      context.throwIfCancelled();
      if (!this.isSameConversation(conversationKey)) throw new Error("Conversation changed before jump.");
      if (!this.isVisible(current) || !this.resultRows(keyword).includes(current) || this.rowFingerprint(current) !== fingerprint)
        return null;
      const before = this.visibleTimestampEvidence(keyword);
      const rowDate = this.rowEvidence(current);
      let prior = null;
      current.click();
      for (let attempt = 0; attempt < 12; attempt += 1) {
        await context.wait(350);
        if (!this.isSameConversation(conversationKey))
          throw new Error("Conversation changed while verifying a jump.");
        const entries = this.visibleTimestampEvidence(keyword);
        const selected = entries.find((entry) => {
          const t = entry.evidence.timestamp;
          if (!Number.isFinite(t) || !entry.exactMatch) return false;
          if (expectedEvidence?.timestamp != null) return t === expectedEvidence.timestamp;
          if (rowDate?.lowerBound != null && (t < rowDate.lowerBound || t > rowDate.upperBound))
            return false;
          return !before.some((old) => old.exactMatch && old.evidence.timestamp === t) || rowDate?.confidence === "EXACT" && t === rowDate.timestamp;
        });
        if (!selected) {
          prior = null;
          continue;
        }
        if (prior === selected.evidence.timestamp)
          return { fingerprint, evidence: selected.evidence, exactMatch: true };
        prior = selected.evidence.timestamp;
      }
      return null;
    }
    messageScroller(transcript = this.transcript()) {
      if (!transcript) return null;
      if (this.scroller && transcript.contains(this.scroller) && this.isVisible(this.scroller) && this.scroller.scrollHeight > this.scroller.clientHeight)
        return this.scroller;
      const candidates = [transcript, ...this.all("div", transcript)].filter(
        (node) => node.clientHeight > 100 && node.scrollHeight > node.clientHeight + 2 && /auto|scroll/u.test(this.window.getComputedStyle(node).overflowY)
      );
      return this.scroller = candidates.sort((a2, b) => b.clientHeight - a2.clientHeight)[0] || transcript;
    }
    // Read only the text of visible notices. Never inspect typed credentials,
    // form values, message bodies, quoted content or unrelated side panels.
    noticeText(el, allowBelowFold = false, includeLabel = true, cache = null) {
      if (excludeNoticeNode(el)) return "";
      const walker = this.document.createTreeWalker(el, this.window.NodeFilter.SHOW_TEXT);
      let value = includeLabel ? (el.getAttribute("aria-label") || "").slice(0, 2400) : "";
      for (let node = walker.nextNode(); node && value.length < 2400; node = walker.nextNode()) {
        const owner = node.parentElement;
        if (excludeNoticeNode(owner) || owner !== el && !this.isVisible(owner, allowBelowFold, cache)) continue;
        value += " " + node.nodeValue.slice(0, 2400 - value.length);
      }
      return normalizeText(value);
    }
    historyBlock(log, cache = null) {
      if (this.window.navigator.onLine === false) return "Offline";
      cache = cache || this.makeCache();
      const notice = "[role=alert],[role=status],[role=banner],[role=note],[role=dialog],[role=alertdialog]";
      const main = log?.closest("main,[role=main]");
      const nodes = new Set(this.all(notice));
      if (log) {
        for (const el of this.all("div,section,p,header,button,[role=button]", log)) {
          if (!excludeNoticeNode(el) && !el.querySelector(messageMarker)) nodes.add(el);
        }
      }
      let result = "None";
      for (const el of nodes) {
        if (excludeNoticeNode(el) || !this.isVisible(el, false, cache)) continue;
        const dialog = el.matches("[role=dialog],[role=alertdialog]");
        if (log && !log.contains(el) && !dialog && (!main || !el.matches("[role=alert],[role=status],[role=banner]") || el.closest("main,[role=main]") !== main)) continue;
        if (dialog && [el, ...this.all("[aria-label],[data-call-type]", el)].some((n) => !excludeNoticeNode(n) && this.isVisible(n, true, cache) && (n.hasAttribute("data-call-type") || /incoming call|answer call|decline call|end call|incoming (audio|video) call|কল ধরুন|কল শেষ|ইনকামিং কল/i.test(n.getAttribute("aria-label") || ""))))
          return "Call";
        const actions = el.matches(notice) ? [
          ...this.all("button,[role=button]", el),
          ...this.all("[aria-label]:not(button):not([role=button])", el)
        ].filter((n) => !excludeNoticeNode(n) && this.isVisible(n, dialog, cache)).slice(0, 32).map((n) => this.noticeText(n, dialog, true, cache).slice(0, 180)).join(" ") : "";
        const text = this.noticeText(el, dialog, true, cache) + " " + actions;
        if (/(?:log|sign) in (?:again|to (?:messenger|facebook))|session (?:has )?expired|আবার লগ ইন|সেশন শেষ/u.test(text))
          return "Login";
        if (/enter (?:your )?(?:\d[ -]digit )?pin|restore (?:your )?(?:messages|chat|history)|sync now|sync your (?:chat|message)|পিন (?:দিন|লিখুন)|(?:বার্তা|মেসেজ|চ্যাট) পুনরুদ্ধার|এখন সিঙ্ক/u.test(text))
          return "Restore";
        if (/you(?:'re|’re| are) offline|no internet(?: connection)?|waiting for (?:a )?(?:network|connection)|reconnecting|ইন্টারনেট সংযোগ নেই|অফলাইনে আছেন/u.test(text))
          result = "Offline";
        else if (/syncing (?:your )?(?:chat|message|history)|restoring (?:your )?(?:chat|message|history)|(?:মেসেজ|বার্তা|চ্যাট) সিঙ্ক হচ্ছে/u.test(text)) {
          if (result !== "Offline") result = "Syncing";
        } else if (result === "None" && /missing messages|history (?:is )?unavailable|messages (?:are )?unavailable|পুরোনো বার্তা পাওয়া যাচ্ছে না/u.test(text))
          result = "Unavailable";
      }
      if (!log && result === "None" && this.all("[aria-busy=true],[role=progressbar]").some((el) => el.closest("main,[role=main]") && !excludeNoticeNode(el) && this.isVisible(el, false, cache))) return "Loading";
      return result;
    }
    historyBusy(log, cache = null) {
      return log.matches("[aria-busy=true]") || this.all("[aria-busy=true],[role=progressbar]", log).some((node) => !node.closest("blockquote,[data-quoted-message],[aria-hidden=true],[hidden],[role=separator]") && this.hasLayout(node, log, cache));
    }
    sampleHistory(container, transcript = this.transcript(), boundaryOnly = false, cache = null) {
      if (!transcript || !container) return { atBoundary: false, stable: false, noLoading: false };
      cache = cache || this.makeCache();
      const reverse = this.styleOf(container, cache).flexDirection === "column-reverse";
      const top = reverse ? container.clientHeight - container.scrollHeight : 0;
      const atBoundary = Math.abs(container.scrollTop - top) <= 3;
      const noLoading = !this.historyBusy(transcript, cache);
      if (boundaryOnly && !atBoundary) return { atBoundary, noLoading };
      let first, firstTop = Infinity;
      for (const node of this.all(MESSAGE_LABEL, transcript)) {
        if (node.closest("[aria-hidden=true],blockquote,[data-quoted-message]") || !this.isVisible(node, false, cache)) continue;
        const y = this.rectOf(node, cache).top;
        if (y < firstTop) {
          first = node;
          firstTop = y;
        }
      }
      const stamp = first ? parseTimestampEvidence(
        first.getAttribute("datetime") || (first.getAttribute("aria-label") || "").split(/ by /i, 1)[0],
        { source: "message-accessibility-label" }
      ) : null;
      const earliestTimestamp = stamp?.precision >= 3 ? stamp : null;
      if (!first) firstTop = this.rectOf(transcript, cache).top;
      const pinned = (node) => {
        for (let el = node; el && el !== transcript; el = el.parentElement)
          if (["fixed", "sticky", "absolute"].includes(this.styleOf(el, cache).position)) return true;
        return false;
      };
      const outsideMessage = (node) => !excludeNoticeNode(node) && !node.querySelector(messageMarker);
      const headers = this.all("header,[role=banner],[role=heading],h2,h3,[role=note]", transcript).filter(
        (e) => this.isVisible(e, false, cache) && outsideMessage(e) && !pinned(e) && this.rectOf(e, cache).bottom <= firstTop + 1
      );
      const head = headers.map((e) => this.noticeText(e, false, true, cache)).join(" ").slice(0, 2400);
      const blocked = /missing messages|sync your (?:chat|message)|history (?:is )?unavailable|restore (?:your )?(?:messages|chat|history)|enter (?:your )?pin to restore|মেসেজ পুনরুদ্ধার|বার্তা পুনরুদ্ধার|পিন দিন/i;
      const restricted = atBoundary && this.all("header,div,section,[role=alert],[role=banner],[role=note]", transcript).some((e) => outsideMessage(e) && this.isVisible(e, false, cache) && blocked.test(this.noticeText(e, false, true, cache)));
      return {
        atBoundary,
        restricted: restricted || blocked.test(head),
        noLoading,
        earliestTimestamp,
        profileHeader: headers.some(
          (h) => this.all("img", h).some((img) => !excludeNoticeNode(img) && this.isVisible(img, false, cache)) && this.all("h2,h3,[role=heading]", h).some((title) => this.isVisible(title, false, cache) && this.noticeText(title, false, false, cache).length > 0)
        ),
        encryptionNotice: /end.to.end encryption|secured with end.to.end|এন্ড টু এন্ড এনক্রিপ/u.test(head),
        introduction: /started a conversation|conversation began|কথোপকথন শুরু/u.test(head)
      };
    }
  };

  // browser/core/candidates.js
  var confidenceWeight = Object.freeze({
    EXACT: 4,
    VERIFIED_DATE: 3,
    ESTIMATED: 2,
    RELATIVE: 1,
    UNKNOWN: 0
  });
  var precisionOf = (candidate) => candidate.evidence?.precision ?? PRECISION.UNKNOWN;
  var timeOf = (candidate) => candidate.evidence?.timestamp;
  function rankCandidates(candidates) {
    return [...candidates].filter((candidate) => Number.isFinite(timeOf(candidate))).sort((a2, b) => {
      const confidence = (confidenceWeight[b.evidence.confidence] ?? 0) - (confidenceWeight[a2.evidence.confidence] ?? 0);
      const precision = precisionOf(b) - precisionOf(a2);
      return confidence || precision || timeOf(a2) - timeOf(b) || a2.ordinal - b.ordinal;
    });
  }
  function mergeCandidate(existing, incoming) {
    if (!existing) return { ...incoming, observations: [incoming.evidence] };
    const replace = precisionOf(incoming) > precisionOf(existing) || precisionOf(incoming) === precisionOf(existing) && timeOf(incoming) < timeOf(existing);
    const selected = replace ? incoming : existing;
    return {
      ...selected,
      observations: [...existing.observations || [], incoming.evidence].filter(Boolean).slice(-8)
    };
  }
  var CandidateStore = class {
    constructor() {
      this.byFingerprint = /* @__PURE__ */ new Map();
      this.ordinal = 0;
    }
    add(candidate) {
      if (!candidate?.fingerprint || !Number.isFinite(timeOf(candidate))) return null;
      const value = { ...candidate, ordinal: this.ordinal++ };
      const merged = mergeCandidate(this.byFingerprint.get(value.fingerprint), value);
      this.byFingerprint.set(value.fingerprint, merged);
      return merged;
    }
    ranked() {
      return rankCandidates([...this.byFingerprint.values()]);
    }
    best() {
      return this.ranked()[0] || null;
    }
    get size() {
      return this.byFingerprint.size;
    }
  };

  // browser/core/cancellation.js
  var RunCancelledError = class extends Error {
    constructor(reason = "cancelled") {
      super(reason);
      this.name = "RunCancelledError";
    }
  };
  var abortedError = (signal) => new RunCancelledError(String(signal.reason || "cancelled"));
  var RunContext = class {
    constructor(runId) {
      this.runId = runId;
      this.controller = new AbortController();
      this.paused = false;
      this.pauseWaiters = /* @__PURE__ */ new Set();
    }
    get signal() {
      return this.controller.signal;
    }
    cancel(reason = "cancelled") {
      if (!this.signal.aborted) this.controller.abort(reason);
      this.resume();
    }
    throwIfCancelled() {
      if (this.signal.aborted) throw abortedError(this.signal);
    }
    pause() {
      this.throwIfCancelled();
      this.paused = true;
    }
    resume() {
      this.paused = false;
      for (const resolve of this.pauseWaiters) resolve();
      this.pauseWaiters.clear();
    }
    async waitUntilResumed() {
      while (this.paused) {
        await new Promise((resolve, reject) => {
          const done = () => {
            this.pauseWaiters.delete(done);
            this.signal.removeEventListener("abort", abort);
            resolve();
          };
          const abort = () => {
            this.pauseWaiters.delete(done);
            reject(abortedError(this.signal));
          };
          this.pauseWaiters.add(done);
          this.signal.addEventListener("abort", abort, { once: true });
        });
        this.throwIfCancelled();
      }
    }
    async wait(milliseconds) {
      this.throwIfCancelled();
      await this.waitUntilResumed();
      await new Promise((resolve, reject) => {
        const done = () => {
          this.signal.removeEventListener("abort", abort);
          resolve();
        };
        const timer = setTimeout(done, milliseconds);
        const abort = () => {
          clearTimeout(timer);
          reject(abortedError(this.signal));
        };
        this.signal.addEventListener("abort", abort, { once: true });
      });
      this.throwIfCancelled();
      await this.waitUntilResumed();
    }
    async race(task, timeoutMs, message = "Operation timed out.") {
      this.throwIfCancelled();
      let timer;
      try {
        return await Promise.race([
          Promise.resolve().then(task),
          new Promise((_, reject) => {
            timer = setTimeout(() => reject(new Error(message)), timeoutMs);
          })
        ]);
      } finally {
        clearTimeout(timer);
      }
    }
  };

  // browser/core/state-machine.js
  var STATES = Object.freeze({
    IDLE: "IDLE",
    INITIALIZING: "INITIALIZING",
    DETECTING_CONVERSATION: "DETECTING_CONVERSATION",
    PREPARING_SEARCH: "PREPARING_SEARCH",
    SEARCHING: "SEARCHING",
    LOADING_RESULTS: "LOADING_RESULTS",
    VALIDATING_RESULTS: "VALIDATING_RESULTS",
    RANKING: "RANKING",
    VERIFYING_JUMP: "VERIFYING_JUMP",
    SCROLLING: "SCROLLING",
    VERIFYING_HISTORY: "VERIFYING_HISTORY",
    PAUSED: "PAUSED",
    WAITING_FOR_NETWORK: "WAITING_FOR_NETWORK",
    RECOVERING: "RECOVERING",
    COMPLETED: "COMPLETED",
    INCOMPLETE_HISTORY: "INCOMPLETE_HISTORY",
    FAILED: "FAILED",
    CANCELLED: "CANCELLED",
    STALLED: "STALLED"
  });
  var KEYWORD_STATES = Object.freeze({
    IDLE: "IDLE",
    PREPARING: "PREPARING",
    ENTERING_KEYWORD: "ENTERING_KEYWORD",
    WAITING_FOR_INITIAL_RESULTS: "WAITING_FOR_INITIAL_RESULTS",
    RESULTS_AVAILABLE: "RESULTS_AVAILABLE",
    READING_RESULTS: "READING_RESULTS",
    LOADING_OLDER_RESULTS: "LOADING_OLDER_RESULTS",
    WAITING_FOR_MUTATION: "WAITING_FOR_MUTATION",
    VERIFYING_PROGRESS: "VERIFYING_PROGRESS",
    VERIFYING_EXHAUSTION: "VERIFYING_EXHAUSTION",
    KEYWORD_EXHAUSTED: "KEYWORD_EXHAUSTED",
    NO_RESULTS: "NO_RESULTS",
    RETRYING: "RETRYING",
    STALLED: "STALLED",
    PAUSED: "PAUSED",
    CANCELLED: "CANCELLED",
    COMPLETED: "COMPLETED",
    ERROR: "ERROR"
  });
  var KEYWORD_TERMINAL = /* @__PURE__ */ new Set([
    KEYWORD_STATES.KEYWORD_EXHAUSTED,
    KEYWORD_STATES.NO_RESULTS,
    KEYWORD_STATES.CANCELLED,
    KEYWORD_STATES.COMPLETED,
    KEYWORD_STATES.ERROR
  ]);
  var TERMINAL = /* @__PURE__ */ new Set([STATES.COMPLETED, STATES.INCOMPLETE_HISTORY, STATES.FAILED, STATES.CANCELLED]);
  var ALLOWED = /* @__PURE__ */ new Map([
    [STATES.IDLE, /* @__PURE__ */ new Set([STATES.INITIALIZING])],
    [STATES.INITIALIZING, /* @__PURE__ */ new Set([STATES.DETECTING_CONVERSATION])],
    [STATES.DETECTING_CONVERSATION, /* @__PURE__ */ new Set([STATES.PREPARING_SEARCH])],
    [STATES.PREPARING_SEARCH, /* @__PURE__ */ new Set([STATES.SEARCHING])],
    [STATES.SEARCHING, /* @__PURE__ */ new Set([STATES.LOADING_RESULTS, STATES.RANKING])],
    [STATES.LOADING_RESULTS, /* @__PURE__ */ new Set([STATES.VALIDATING_RESULTS, STATES.SEARCHING, STATES.RANKING])],
    [STATES.VALIDATING_RESULTS, /* @__PURE__ */ new Set([STATES.SEARCHING, STATES.RANKING, STATES.VERIFYING_JUMP])],
    [STATES.RANKING, /* @__PURE__ */ new Set([STATES.VERIFYING_JUMP, STATES.SCROLLING])],
    [STATES.VERIFYING_JUMP, /* @__PURE__ */ new Set([STATES.SEARCHING, STATES.SCROLLING, STATES.RANKING])],
    [STATES.SCROLLING, /* @__PURE__ */ new Set([STATES.VERIFYING_HISTORY])],
    [STATES.VERIFYING_HISTORY, /* @__PURE__ */ new Set([STATES.SCROLLING])],
    [STATES.WAITING_FOR_NETWORK, /* @__PURE__ */ new Set([STATES.RECOVERING, STATES.SEARCHING, STATES.SCROLLING])],
    [STATES.RECOVERING, /* @__PURE__ */ new Set([STATES.SEARCHING, STATES.SCROLLING])],
    [
      STATES.STALLED,
      /* @__PURE__ */ new Set([STATES.SEARCHING, STATES.PREPARING_SEARCH, STATES.RECOVERING, STATES.VALIDATING_RESULTS])
    ]
  ]);
  var StateMachine = class {
    constructor(onChange = () => {
    }) {
      this.state = STATES.IDLE;
      this.resumeState = null;
      this.onChange = onChange;
      this.history = [STATES.IDLE];
    }
    transition(next, details = {}) {
      if (!Object.values(STATES).includes(next)) throw new Error(`Unknown FirstChat state: ${next}`);
      if (this.state === next) return this.state;
      if (TERMINAL.has(this.state)) throw new Error(`Cannot transition from terminal state ${this.state}`);
      if (next === STATES.PAUSED) return this.pause(details);
      if (this.state === STATES.PAUSED && !TERMINAL.has(next))
        throw new Error("Resume a paused run before changing state.");
      if (!TERMINAL.has(next) && next !== STATES.STALLED && !ALLOWED.get(this.state)?.has(next))
        throw new Error(`Illegal FirstChat transition: ${this.state} -> ${next}`);
      return this.#set(next, details);
    }
    pause(details = {}) {
      if (this.state === STATES.PAUSED) return this.state;
      if (TERMINAL.has(this.state) || this.state === STATES.IDLE)
        throw new Error(`Cannot pause state ${this.state}`);
      this.resumeState = this.state;
      return this.#set(STATES.PAUSED, details);
    }
    resume(details = {}) {
      if (this.state !== STATES.PAUSED || !this.resumeState) throw new Error("FirstChat is not paused.");
      const next = this.resumeState;
      this.resumeState = null;
      return this.#set(next, details);
    }
    isTerminal() {
      return TERMINAL.has(this.state);
    }
    isPaused() {
      return this.state === STATES.PAUSED;
    }
    #set(next, details) {
      const previous = this.state;
      this.state = next;
      this.history.push(next);
      if (this.history.length > 32) this.history.shift();
      this.onChange({ state: next, previous, details, history: [...this.history] });
      return next;
    }
  };

  // browser/core/history-detector.js
  var HISTORY_RESULT = Object.freeze({
    FIRST_MESSAGE_VERIFIED: "FIRST_MESSAGE_VERIFIED",
    EARLIEST_ACCESSIBLE_MESSAGE: "EARLIEST_ACCESSIBLE_MESSAGE",
    HISTORY_UNAVAILABLE: "HISTORY_UNAVAILABLE",
    HISTORY_LOADING_STALLED: "HISTORY_LOADING_STALLED",
    PARTIAL_RESULT: "PARTIAL_RESULT",
    ERROR: "ERROR",
    BEGINNING_OF_AVAILABLE_HISTORY: "BEGINNING_OF_AVAILABLE_HISTORY",
    POSSIBLE_BEGINNING: "POSSIBLE_BEGINNING",
    INCOMPLETE_HISTORY: "INCOMPLETE_HISTORY",
    NAVIGATION_STALLED: "NAVIGATION_STALLED",
    SEARCH_FAILED: "SEARCH_FAILED",
    CANCELLED: "CANCELLED"
  });
  function classifyHistoryBoundary(sample = {}) {
    const atBoundary = Boolean(sample.atBoundary);
    const stable = Boolean(sample.stable);
    const noLoading = Boolean(sample.noLoading);
    const hasEarliestMessage = Boolean(sample.earliestTimestamp?.timestamp);
    const contextual = [sample.profileHeader, sample.encryptionNotice, sample.introduction].filter(
      Boolean
    ).length;
    const expectedEarlier = Number.isFinite(sample.expectedEarlierTimestamp) && (!hasEarliestMessage || sample.expectedEarlierTimestamp < sample.earliestTimestamp.timestamp);
    const signals = { atBoundary, stable, noLoading, hasEarliestMessage, contextual };
    if (expectedEarlier)
      return { category: HISTORY_RESULT.INCOMPLETE_HISTORY, confidence: "medium", signals };
    if (atBoundary && stable && noLoading && hasEarliestMessage && contextual >= 1)
      return {
        category: HISTORY_RESULT.BEGINNING_OF_AVAILABLE_HISTORY,
        confidence: contextual >= 2 ? "high" : "medium",
        signals
      };
    if (atBoundary && stable && noLoading && hasEarliestMessage)
      return { category: HISTORY_RESULT.POSSIBLE_BEGINNING, confidence: "medium", signals };
    return { category: HISTORY_RESULT.NAVIGATION_STALLED, confidence: "low", signals };
  }

  // browser/storage/storage-manager.js
  async function saveCheckpoint(value) {
    state.cursor = value;
  }
  async function getCheckpoint() {
    return state.cursor;
  }
  async function clearCheckpoint() {
    state.cursor = null;
  }
  var state = { cursor: null };

  // browser/engine/runner.js
  var FirstChatRunner = class {
    constructor(adapter, options = {}, onUpdate = () => {
    }) {
      this.adapter = adapter;
      this.options = options;
      this.onUpdate = onUpdate;
      this.context = null;
      this.machine = null;
      this.candidates = null;
      this.jumpRequested = false;
      this.pendingKeywordAction = null;
      this.skipped = /* @__PURE__ */ new Set();
    }
    update(payload) {
      this.onUpdate({
        ...payload,
        candidates: this.candidates?.size || 0,
        state: payload.state || this.machine?.state
      });
    }
    pause() {
      if (this.pendingKeywordAction || !this.context || this.machine?.isTerminal() || this.machine?.isPaused())
        return;
      this.context.pause();
      this.machine.pause();
      this.update({ status: "Paused safely." });
    }
    resume() {
      if (!this.context || !this.machine?.isPaused()) return;
      this.context.resume();
      this.machine.resume();
      this.update({ status: "Resumed." });
    }
    stop() {
      this.context?.cancel("Stopped by the user.");
    }
    retry() {
      this.pendingKeywordAction?.("retry");
    }
    skip() {
      this.pendingKeywordAction?.("skip");
    }
    waitForKeywordAction(context) {
      return new Promise((resolve, reject) => {
        const abort = () => {
          this.pendingKeywordAction = null;
          reject(new RunCancelledError("Stopped while a keyword was stalled."));
        };
        this.pendingKeywordAction = (action) => {
          context.signal.removeEventListener("abort", abort);
          this.pendingKeywordAction = null;
          resolve(action);
        };
        context.signal.addEventListener("abort", abort, { once: true });
      });
    }
    requestJump() {
      this.jumpRequested = true;
      this.update({ status: "Will jump to the best verified result after the current search." });
    }
    async checkpoint(value, conversationKey) {
      try {
        await saveCheckpoint({ conversationKey, ...value }, this.options);
      } catch {
        this.update({ status: "Progress is continuing without a saved checkpoint." });
      }
    }
    async run() {
      const runId = globalThis.crypto?.randomUUID?.() || `${Date.now()}-${Math.random()}`;
      this.context = new RunContext(runId);
      this.candidates = new CandidateStore();
      this.machine = new StateMachine((event) => this.update(event));
      const conversationKey = this.adapter.currentConversationKey();
      const plan = createSearchPlan(
        this.options.searchMode || SEARCH_MODES.EXHAUSTIVE,
        this.options.customKeywords || [],
        this.options.enabledCategories || [],
        this.options.disabledKeywords || []
      );
      this.target = this.options.searchMode === SEARCH_MODES.TARGET_DATE && this.options.targetDate ? +/* @__PURE__ */ new Date(this.options.targetDate + "T00:00:00") : null;
      this.key = conversationKey;
      this.adapter.target = this.target;
      const ctx = this.context;
      const guard = ctx.throwIfCancelled.bind(ctx);
      ctx.throwIfCancelled = () => {
        guard();
        if (!this.adapter.isSameConversation(conversationKey))
          throw new RunCancelledError("Conversation changed");
      };
      const wait = ctx.wait.bind(ctx);
      ctx.wait = async (ms) => {
        await wait(ms);
        for (let n = 0; this.adapter.window?.navigator?.onLine === false; n++) {
          if (n >= 240) throw Error("Tab or network unavailable");
          this.update({ status: "Waiting for visible tab and connection" });
          await wait(500);
        }
        ctx.throwIfCancelled();
      };
      try {
        this.machine.transition(STATES.INITIALIZING);
        this.update({ status: "Preparing FirstChat", total: plan.length, completed: 0 });
        this.machine.transition(STATES.DETECTING_CONVERSATION);
        await ctx.wait(0);
        if (this.options.searchMode === SEARCH_MODES.TARGET_DATE && !this.target)
          throw Error("Choose a target date in Settings.");
        if (!conversationKey || !this.adapter.transcript())
          throw new Error("Open a full Messenger conversation before starting FirstChat.");
        this.machine.transition(STATES.PREPARING_SEARCH);
        if (!await this.adapter.prepareSearch(this.context, conversationKey))
          throw new Error("Conversation search is unavailable in this Messenger layout.");
        let completed = 0;
        let bestTime = Number.POSITIVE_INFINITY;
        let bestIndex = -1;
        const saved = this.options.autoResume ? await getCheckpoint(conversationKey, this.options) : null;
        let incomplete = !!saved;
        const remember2 = async (index) => this.checkpoint(
          {
            completed,
            bestIndex,
            bestTime: Number.isFinite(bestTime) ? bestTime : null,
            pendingKeywordIndex: index,
            skipped: this.skipped.size,
            candidates: this.candidates.ranked().map((c) => ({ index: c.planIndex, time: c.evidence.timestamp }))
          },
          conversationKey
        );
        if (saved) {
          completed = saved.completed;
          for (let n = 0; n < saved.skipped; n++) this.skipped.add(-n - 1);
          for (const c of saved.candidates)
            this.candidates.add({
              fingerprint: "resume:" + c.index,
              needsRestore: true,
              keyword: plan[c.index].value,
              planIndex: c.index,
              evidence: { timestamp: c.time, precision: 3, confidence: "VERIFIED_DATE" }
            });
          bestIndex = saved.bestIndex ?? -1;
          bestTime = saved.bestTime ?? Infinity;
        }
        if (!plan.length) throw Error("Enable at least one keyword.");
        if (saved?.pendingKeywordIndex === plan.length) this.machine.transition(STATES.SEARCHING);
        for (let index = saved?.pendingKeywordIndex ?? 0; index < plan.length; index += 1) {
          await ctx.wait(0);
          const item = plan[index];
          await remember2(index);
          await ctx.wait(0);
          this.context.throwIfCancelled();
          if (!this.adapter.isSameConversation(conversationKey))
            throw new Error("Conversation changed; FirstChat stopped to protect the current chat.");
          this.machine.transition(STATES.SEARCHING);
          this.update({
            state: "ENTERING_KEYWORD",
            status: `Searching: ${item.value}`,
            keyword: item.value,
            total: plan.length,
            completed,
            heuristic: this.options.searchMode === SEARCH_MODES.SMART
          });
          if (!this.adapter.findSearchInput()) await this.adapter.prepareSearch(ctx, conversationKey);
          const field = this.adapter.findSearchInput();
          if (!field) throw new Error("Conversation search field was closed.");
          if (field.value) {
            this.adapter.setSearchValue(field, "", ctx, conversationKey);
            await ctx.wait(200);
          }
          this.adapter.setSearchValue(
            this.adapter.findSearchInput(),
            item.value,
            this.context,
            conversationKey
          );
          this.machine.transition(STATES.LOADING_RESULTS);
          let rows;
          let keywordStatus;
          while (true) {
            rows = await this.adapter.loadResults(
              item.value,
              this.context,
              (progress) => this.update({
                state: progress.state || "WAITING_FOR_INITIAL_RESULTS",
                status: `Loading results: ${item.value}`,
                keyword: item.value,
                total: plan.length,
                completed,
                results: progress.discovered
              })
            );
            keywordStatus = this.adapter.lastLoadStatus || "STALLED";
            if (keywordStatus === "EXHAUSTED" || keywordStatus === "NO_RESULTS") break;
            this.machine.transition(STATES.STALLED);
            ctx.throwIfCancelled();
            const decision = this.waitForKeywordAction(ctx);
            this.update({
              state: "STALLED",
              status: `Cannot verify whether older ${item.value} results remain. Retry, Skip keyword, or Stop.`,
              keyword: item.value,
              completed,
              total: plan.length,
              pendingKeywordIndex: index,
              controls: ["retry", "skip", "stop"]
            });
            const action = await decision;
            await ctx.wait(0);
            this.context.throwIfCancelled();
            if (action === "skip") {
              this.adapter.pending = null;
              this.skipped.add(index);
              keywordStatus = "SKIPPED";
              break;
            }
            this.machine.transition(STATES.SEARCHING);
            if (!await this.adapter.prepareSearch(ctx, conversationKey))
              throw Error("Search unavailable");
            const retryField = this.adapter.findSearchInput();
            if (retryField.value !== item.value)
              this.adapter.setSearchValue(retryField, item.value, ctx, conversationKey);
            this.update({
              status: `Retrying: ${item.value}`,
              state: "RETRYING",
              keyword: item.value,
              completed,
              total: plan.length
            });
            this.machine.transition(STATES.LOADING_RESULTS);
          }
          this.machine.transition(STATES.VALIDATING_RESULTS);
          if (keywordStatus === "SKIPPED") {
            await remember2(index + 1);
            this.update({ skipped: this.skipped.size });
            continue;
          }
          this.update({ state: keywordStatus === "EXHAUSTED" ? "KEYWORD_EXHAUSTED" : "NO_RESULTS" });
          const first = this.adapter.chooseOldestVisibleRow(rows);
          const initial = first && this.adapter.rowEvidence?.(first);
          const possible = rows.filter((row) => {
            const e = this.adapter.rowEvidence?.(row);
            return row === first || !initial || !e || e.lowerBound == null || e.lowerBound <= initial.upperBound;
          });
          if (keywordStatus === "EXHAUSTED" && !possible.length) incomplete = true;
          let matched = null;
          for (const row of possible) {
            this.machine.transition(STATES.VERIFYING_JUMP);
            const hit = await this.adapter.jumpToRow(item.value, row, ctx, void 0, conversationKey);
            if (!hit?.evidence?.timestamp) {
              incomplete = true;
              continue;
            }
            const score = (t) => this.target ? Math.abs(t - this.target) : t;
            if (!matched || score(hit.evidence.timestamp) < score(matched.evidence.timestamp))
              matched = hit;
          }
          if (matched) this.candidates.add({ ...matched, keyword: item.value, planIndex: index });
          completed += 1;
          this.update({ completed, total: plan.length, earliest: this.candidates.best()?.evidence });
          const best = this.candidates.best();
          if (best?.evidence?.timestamp < bestTime) {
            bestTime = best.evidence.timestamp;
            bestIndex = best.planIndex;
          }
          await remember2(index + 1);
        }
        await ctx.wait(0);
        const candidates = this.candidates.ranked().sort((a2, b) => a2.evidence.timestamp - b.evidence.timestamp);
        if (this.target)
          candidates.sort(
            (a2, b) => Math.abs(a2.evidence.timestamp - this.target) - Math.abs(b.evidence.timestamp - this.target)
          );
        if (!candidates.length) {
          this.machine.transition(STATES.FAILED);
          return {
            category: HISTORY_RESULT.HISTORY_UNAVAILABLE,
            message: "No usable dated search result was verified."
          };
        }
        this.machine.transition(STATES.RANKING);
        let verified = null;
        for (const candidate of candidates) {
          this.context.throwIfCancelled();
          await ctx.wait(0);
          if (!await this.adapter.prepareSearch(ctx, conversationKey)) break;
          this.adapter.setSearchValue(
            this.adapter.findSearchInput(),
            candidate.keyword,
            ctx,
            conversationKey
          );
          const rows = await this.adapter.loadResults(candidate.keyword, this.context);
          if (this.adapter.lastLoadStatus !== "EXHAUSTED") {
            incomplete = true;
            continue;
          }
          const row = candidate.needsRestore ? this.adapter.chooseOldestVisibleRow(rows) : rows.find((item) => this.adapter.rowFingerprint(item) === candidate.fingerprint);
          if (!row) continue;
          this.machine.transition(STATES.VERIFYING_JUMP);
          const hit = await this.adapter.jumpToRow(
            candidate.keyword,
            row,
            this.context,
            candidate.evidence,
            conversationKey
          );
          if (hit) {
            candidate.evidence = hit.evidence;
            verified = candidate;
            break;
          }
          this.machine.transition(STATES.RANKING);
        }
        if (!verified) {
          this.machine.transition(STATES.FAILED);
          return {
            category: HISTORY_RESULT.HISTORY_UNAVAILABLE,
            message: "A search result was found but could not be safely revalidated."
          };
        }
        await this.adapter.closeSearch?.(ctx, conversationKey);
        this.machine.transition(STATES.SCROLLING);
        const result = await this.scrollToBoundary(verified.evidence);
        if (result.category === HISTORY_RESULT.BEGINNING_OF_AVAILABLE_HISTORY || result.category === "TARGET_REACHED")
          try {
            await clearCheckpoint(conversationKey);
          } catch {
          }
        if (incomplete || this.skipped.size || verified !== candidates[0])
          return {
            ...result,
            category: "PARTIAL_RESULT",
            message: "Partial search. Some results were skipped or could not be verified."
          };
        return {
          ...result,
          category: {
            BEGINNING_OF_AVAILABLE_HISTORY: "EARLIEST_ACCESSIBLE_MESSAGE",
            POSSIBLE_BEGINNING: "PARTIAL_RESULT",
            INCOMPLETE_HISTORY: "HISTORY_UNAVAILABLE",
            NAVIGATION_STALLED: "HISTORY_LOADING_STALLED"
          }[result.category] || result.category
        };
      } catch (error) {
        if (error instanceof RunCancelledError) {
          if (!this.machine.isTerminal()) this.machine.transition(STATES.CANCELLED);
          return { category: HISTORY_RESULT.CANCELLED, message: "Stopped safely." };
        }
        if (!this.machine.isTerminal()) this.machine.transition(STATES.FAILED);
        return {
          category: HISTORY_RESULT.ERROR,
          message: error?.message || "FirstChat could not continue safely."
        };
      }
    }
    async scrollToBoundary(bestEvidence) {
      let container = this.adapter.messageScroller();
      if (!container) throw new Error("Message scrolling container was not found.");
      let prior = "";
      let stable = 0;
      let busy = false;
      let delay = 450;
      for (let step = 0; !this.context.signal.aborted; step += 1) {
        await this.context.wait(0);
        container = this.adapter.messageScroller();
        if (!container || container.isConnected === false) {
          if (++stable >= 20) throw Error("Transcript unavailable");
          await this.context.wait(800);
          continue;
        }
        if (this.target) {
          const visible = this.adapter.visibleTimestampEvidence().map((x) => x.evidence);
          const reached = visible.find(
            (e) => new Date(e.timestamp).toDateString() === new Date(this.target).toDateString()
          );
          if (reached) {
            this.machine.transition(STATES.COMPLETED);
            return { category: "TARGET_REACHED", message: "Requested day visible.", evidence: reached };
          }
        }
        const style = this.adapter.window?.getComputedStyle?.(container) || globalThis.getComputedStyle?.(container) || { flexDirection: "column" };
        const top = style.flexDirection === "column-reverse" ? container.clientHeight - container.scrollHeight : 0;
        if (!busy) {
          if (this.target) {
            const visible = this.adapter.visibleTimestampEvidence();
            if (!visible.length) throw Error("No visible timestamp to determine direction");
            const forward = visible.every((x) => x.evidence.timestamp < this.target);
            container.scrollTop += container.clientHeight * 0.75 * (forward ? 1 : -1);
          } else if (Math.abs(container.scrollTop - top) > 2) container.scrollTop = top;
        }
        await this.context.wait(delay);
        if (container.isConnected === false || container !== this.adapter.messageScroller()) {
          stable = 0;
          continue;
        }
        this.machine.transition(STATES.VERIFYING_HISTORY);
        const sample = this.adapter.sampleHistory(container);
        if (sample.restricted) {
          this.machine.transition(STATES.INCOMPLETE_HISTORY);
          return {
            category: "HISTORY_UNAVAILABLE",
            message: "Messenger indicates restricted or unsynchronized history.",
            evidence: bestEvidence
          };
        }
        if (sample.earliestTimestamp?.timestamp < bestEvidence.timestamp)
          bestEvidence = sample.earliestTimestamp;
        busy = !sample.noLoading;
        delay = busy ? Math.min(delay * 1.5, 2e3) : Math.max(350, delay * 0.85);
        const signature = `${Math.round(container.scrollTop)}|${container.scrollHeight}|${sample.earliestTimestamp?.timestamp || ""}|${sample.atBoundary}|${sample.noLoading}`;
        stable = signature === prior ? stable + 1 : 0;
        prior = signature;
        this.update({
          status: "Loading earlier messages",
          steps: step + 1,
          earliest: sample.earliestTimestamp,
          total: 0,
          completed: 0
        });
        if (stable === 5 && !busy && !this.target && container.scrollHeight > container.clientHeight) {
          container.scrollTop = top + Math.min(160, container.clientHeight * 0.3);
          await this.context.wait(300);
        }
        if (stable >= (busy ? 15 : 10)) {
          const classification = classifyHistoryBoundary({
            ...sample,
            stable: true,
            expectedEarlierTimestamp: this.target ? Math.min(new Date(this.target).setHours(23, 59, 59, 999), bestEvidence.timestamp) : bestEvidence?.timestamp
          });
          this.machine.transition(
            classification.category === HISTORY_RESULT.BEGINNING_OF_AVAILABLE_HISTORY ? STATES.COMPLETED : STATES.INCOMPLETE_HISTORY
          );
          return {
            category: classification.category,
            confidence: classification.confidence,
            evidence: sample.earliestTimestamp || null,
            message: classification.category === HISTORY_RESULT.BEGINNING_OF_AVAILABLE_HISTORY ? "Reached the beginning of history available in this browser." : "Earlier history could not be fully verified."
          };
        }
        this.machine.transition(STATES.SCROLLING);
        if (!busy && !this.target && stable > 0 && step > 0 && step % 20 === 0) {
          container.scrollTop = top + Math.min(240, container.clientHeight / 2);
          await this.context.wait(220);
        }
      }
      this.machine.transition(STATES.INCOMPLETE_HISTORY);
      return {
        category: HISTORY_RESULT.HISTORY_LOADING_STALLED,
        message: "Scrolling stopped at the safety limit without enough boundary evidence."
      };
    }
  };

  // browser/analytics/count-policy.js
  var COUNTER_MODES = Object.freeze({
    LIVE: "live",
    FULL_HISTORY: "full-history",
    OFFLINE_EXPORT: "offline-export"
  });
  var MESSAGE_KINDS = Object.freeze([
    "text",
    "photo",
    "video",
    "voice",
    "sticker",
    "gif",
    "link",
    "reel",
    "attachment",
    "file",
    "unknown"
  ]);
  var EVENT_KINDS = Object.freeze([
    "audio-call",
    "video-call",
    "missed-call",
    "reaction",
    "system",
    "unsent",
    "deleted"
  ]);
  var WINDOWS_1252_BYTES = Object.freeze({
    8364: 128,
    8218: 130,
    402: 131,
    8222: 132,
    8230: 133,
    8224: 134,
    8225: 135,
    710: 136,
    8240: 137,
    352: 138,
    8249: 139,
    338: 140,
    381: 142,
    8216: 145,
    8217: 146,
    8220: 147,
    8221: 148,
    8226: 149,
    8211: 150,
    8212: 151,
    732: 152,
    8482: 153,
    353: 154,
    8250: 155,
    339: 156,
    382: 158,
    376: 159
  });
  function isReelLink(value) {
    return typeof value === "string" && /^https?:\/\/(?:[a-z0-9-]+\.)*(?:facebook\.com|instagram\.com)\/(?:share\/r|reels?)\/[a-z0-9_-]+/i.test(
      value
    );
  }
  function collection(value) {
    return Array.isArray(value) && value.length > 0;
  }
  function classifyMessageRecord(record = {}) {
    const type = String(record.type ?? record.event_type ?? "").trim().toLocaleLowerCase();
    if (record.is_unsent === true || type.includes("unsent"))
      return { countable: false, eventKind: "unsent" };
    if (record.deleted === true || record.is_deleted === true || type.includes("deleted"))
      return { countable: false, eventKind: "deleted" };
    if (type.includes("reaction") || record.reaction === true)
      return { countable: false, eventKind: "reaction" };
    if (record.call_duration != null || type.includes("call")) {
      const detail = String(record.call_type ?? type).toLocaleLowerCase();
      return {
        countable: false,
        eventKind: detail.includes("missed") ? "missed-call" : detail.includes("video") ? "video-call" : "audio-call"
      };
    }
    if (["subscribe", "unsubscribe", "system", "event", "notification"].some((token) => type.includes(token)))
      return { countable: false, eventKind: "system" };
    if (["typing", "separator", "timestamp"].some((token) => type.includes(token)))
      return { countable: false, eventKind: "system" };
    const url = record.share?.link ?? record.share?.url ?? (typeof record.share === "string" ? record.share : void 0);
    const text = typeof record.content === "string" ? record.content.trim() : "";
    const plainLink = /^https?:\/\/[^\s]+$/i.test(text);
    if (type === "reel" || type === "reels" || record.reel || isReelLink(url) || plainLink && isReelLink(text))
      return { countable: true, kind: "reel" };
    if (type === "link" || url || plainLink) return { countable: true, kind: "link" };
    const kind = collection(record.audio_files) || collection(record.audioFiles) ? "voice" : collection(record.videos) ? "video" : collection(record.photos) ? "photo" : record.sticker ? "sticker" : collection(record.gifs) ? "gif" : record.share ? "link" : collection(record.files) ? "file" : collection(record.attachments) ? "attachment" : String(record.content ?? "").trim() ? "text" : "unknown";
    if (kind === "unknown") return { countable: false, eventKind: "system" };
    return { countable: true, kind };
  }

  // browser/live/scan.js
  var messageLabel = '[aria-label^="Enter, \u09AE\u09C7\u09B8\u09C7\u099C \u09AA\u09BE\u09A0\u09BE\u09A8\u09CB"],[aria-label^="Enter, Message sent "],[aria-label^="Message sent "],[aria-label^="\u09AE\u09C7\u09B8\u09C7\u099C \u09AA\u09BE\u09A0\u09BE\u09A8\u09CB"]';
  var selector = "[data-message-id]," + messageLabel;
  var ownMetadata = (n) => !n.closest("blockquote,[data-quoted-message],[aria-hidden=true],[role=separator]");
  function messageContainer(label, log) {
    if (label.hasAttribute("data-message-id")) return label;
    const nested = [...label.querySelectorAll("[data-message-id]")].filter((n) => !n.closest("blockquote,[data-quoted-message],[role=separator]"));
    if (nested.length) return nested.length === 1 ? nested[0] : label;
    for (let p = label.parentElement; p && p !== log; p = p.parentElement) {
      if (p.hasAttribute("data-message-id")) return p;
      if ([...p.querySelectorAll(messageLabel)].filter(ownMetadata).length !== 1) break;
      const ids = [...p.querySelectorAll("[data-message-id]")].filter(ownMetadata);
      if (ids.length === 1) return ids[0];
      if (ids.length > 1) break;
    }
    return label;
  }
  function mediaKind(node, labelled) {
    const declared = (node.getAttribute("data-message-type") || labelled.getAttribute("data-message-type") || "").trim().toLowerCase().replace(/[_ ]/g, "-");
    if (/unsent|deleted|reaction/.test(declared)) return declared;
    const own = (selector2) => [...node.querySelectorAll(selector2)].filter((n) => !n.closest("blockquote,[data-quoted-message],[aria-hidden=true]"));
    const call = node.getAttribute("data-call-type") || own("[data-call-type]")[0]?.getAttribute("data-call-type");
    const card = own("[aria-label]").map((n) => n.getAttribute("aria-label")).find((x) => /^(?:(?:missed|incoming|outgoing) )?(?:audio|video|voice) call(?: ended)?$|^(?:মিসড |ইনকামিং )?(?:অডিও|ভিডিও|ভয়েস|ভয়েস) কল$/iu.test(x));
    const event = call || (declared.includes("call") ? declared : "") || card || (node.hasAttribute("data-call-duration") ? "call" : "");
    if (event) return /missed|মিসড/i.test(event) ? "missed-call" : /video|ভিডিও/i.test(event) ? "video-call" : "audio-call";
    if (/^(voice|voice-?message|voice-?note|audio-?message|ptt)$/.test(declared) || own("[data-voice-message], [aria-label]").some((n) => n.hasAttribute("data-voice-message") || /^(?:(?:play|pause|resume) )?(?:voice (?:message|note)|audio message)|^(?:ভয়েস|ভয়েস|অডিও) (?:মেসেজ|বার্তা)/iu.test(n.getAttribute("aria-label"))) || own("audio").length && !own("a[download]").length && declared !== "file") return "voice";
    return declared;
  }
  function rowHasLayout(node, stopAt = null, cache = null) {
    if (!node?.isConnected || node.getClientRects().length === 0) return false;
    if (node.checkVisibility && !node.checkVisibility({ checkOpacity: true, checkVisibilityCSS: true })) return false;
    const rectOf = (el) => {
      if (!cache) return el.getBoundingClientRect();
      let r = cache.rects.get(el);
      if (!r) {
        r = el.getBoundingClientRect();
        cache.rects.set(el, r);
      }
      return r;
    };
    const styleOf = (el) => {
      if (!cache) return getComputedStyle(el);
      let s = cache.styles.get(el);
      if (!s) {
        s = getComputedStyle(el);
        cache.styles.set(el, s);
      }
      return s;
    };
    const box = rectOf(node);
    if (box.width <= 0 || box.height <= 0) return false;
    for (let p = node.parentElement; p && p !== stopAt; p = p.parentElement) {
      const s = styleOf(p);
      if (Number(s.opacity) === 0) return false;
      if (s.overflowX === "visible" && s.overflowY === "visible") continue;
      if (s.overflowX !== "visible" && p.clientWidth === 0 || s.overflowY !== "visible" && p.clientHeight === 0) return false;
      if (/^(hidden|clip)$/.test(s.overflowX) || /^(hidden|clip)$/.test(s.overflowY)) {
        const rect = rectOf(p);
        if (/^(hidden|clip)$/.test(s.overflowX) && (box.left >= rect.right || box.right <= rect.left)) return false;
        if (/^(hidden|clip)$/.test(s.overflowY) && (box.top >= rect.bottom || box.bottom <= rect.top)) return false;
      }
    }
    return true;
  }
  function readBatch(log, gaps = [], reverseBox = null, layout = null, cache = null) {
    const marker = "[role=progressbar],[aria-busy=true]";
    const excluded2 = "blockquote,[data-quoted-message],[role=separator]";
    const pairs = /* @__PURE__ */ new Map(), slots = [];
    for (const n of log.querySelectorAll(selector + "," + marker)) {
      if (n.closest(excluded2) || n.parentElement?.closest("[data-message-id]")) continue;
      if (!n.dataset.messageId && n.matches(messageLabel)) {
        const bubble = messageContainer(n, log);
        if (bubble !== n && !bubble.closest(excluded2)) {
          if (!n.closest("[aria-hidden=true]")) pairs.set(bubble, n);
          continue;
        }
        if (n.querySelector("[data-message-id]") || n.parentElement?.closest(messageLabel)) continue;
      } else if (!n.dataset.messageId && n.parentElement?.closest(marker)) continue;
      slots.push(n);
    }
    if (reverseBox && slots.every((n) => reverseBox.contains(n))) {
      const groups = /* @__PURE__ */ new Map();
      for (const node of slots) {
        let root = node;
        while (root.parentElement && root.parentElement !== reverseBox) root = root.parentElement;
        if (!groups.has(root)) groups.set(root, []);
        groups.get(root).push(node);
      }
      slots.splice(0, slots.length, ...[...groups.values()].reverse().flat());
    }
    const visibleIds = /* @__PURE__ */ new Set(), pending = /* @__PURE__ */ new Set(), rows = [];
    for (const node of slots) {
      const id = node.dataset.messageId;
      const loading = node.matches(marker) || node.closest("[role=progressbar]");
      const hasBox = rowHasLayout(node, log, cache);
      if (layout) layout.push({ node, hasBox });
      const mounted = hasBox && !node.closest("[aria-hidden=true]");
      if (loading || !mounted) {
        if (id || !loading && node.matches(messageLabel) || loading && mounted) pending.add(node);
        continue;
      }
      const own = (selector2) => [...node.querySelectorAll(selector2)].filter(ownMetadata);
      const labelled = pairs.get(node) || (node.matches?.(messageLabel) ? node : own(messageLabel)[0] || node);
      const label = labelled.getAttribute("aria-label") || "";
      const sender = node.getAttribute("data-sender") || label.match(/^(?:Enter,\s*)?Message sent [^\n]*? by ([^:\n]{1,100})(?::|$)/i)?.[1]?.trim() || label.match(/(?:প্রেরক|পাঠিয়েছেন|পাঠিয়েছেন)\s+([^:\n]{1,100})(?::|$)/u)?.[1]?.trim();
      const time = own("time[datetime]")[0]?.dateTime || label.split(/ by /i, 1)[0];
      const timestamp = parseTimestampEvidence(time)?.timestamp;
      const photos = own('img[alt="Photo" i],img[alt="\u099B\u09AC\u09BF"],img[alt^="May be an image" i],a[href*="/photo"] img');
      const photoItems = new Set(photos.map((img) => img.closest('a[href*="/photo"]') || img));
      const links = [
        ...node.matches?.("a[href]") ? [node] : [],
        ...own("a[href]")
      ].filter((a2) => !a2.closest("[aria-hidden=true]")).map((a2) => a2.getAttribute("href") || "");
      const reel = links.some((x) => isReelLink(x) || /^\/(?:share\/r|reels?)\/[\w-]+/i.test(x));
      const link = links.some(
        (x) => /^https?:\/\//i.test(x) && !/^https?:\/\/(?:\w+\.)?facebook\.com\/(?:photo|messages|profile\.php|people)(?:[.?/]|$)/i.test(
          x
        )
      );
      const type = mediaKind(node, labelled) || (own("a[download]").length ? "file" : reel ? "reel" : links.some((h) => /\/posts\//.test(h)) ? "post" : own("video").length ? "video" : own("audio").length ? "audio" : own('img[alt="Sticker"]').length ? "sticker" : photos.length ? "photo" : link ? "link" : "text");
      const record = {
        photoCount: type === "photo" ? photoItems.size : 0,
        id: node.getAttribute("data-message-id") || void 0,
        sender: node.getAttribute("data-is-self") === "true" || /^(you|আপনি)$/i.test(sender || "") ? "You" : sender,
        timestamp,
        type,
        hint: node.hasAttribute?.("data-forwarded") ? "forwarded" : node.hasAttribute?.("data-edited") ? "edited" : node.querySelector("blockquote,[data-quoted-message]") ? "reply" : own("a[download]").length ? "file" : links.some((h) => /\/posts\//.test(h)) ? "post" : own('img[alt="GIF" i]').length ? "gif" : null,
        media: node.getAttribute("data-message-id") ? null : [type, node.querySelectorAll("img,video,audio").length, links.length].join("-"),
        ...{
          link: { share: {} },
          reel: { reel: true },
          photo: { photos: [{}] },
          video: { videos: [{}] },
          voice: { audio_files: [{}] },
          audio: { audio_files: [{}] },
          sticker: { sticker: {} }
        }[type],
        content: node.innerText || label.match(/ by [^:\n]+:\s*([\s\S]*)/i)?.[1] || void 0
      };
      if (id && !record.content?.trim() && !record.hint && /^(text|unknown)$/.test(type)) {
        pending.add(node);
        continue;
      }
      rows.push(record);
      if (id) visibleIds.add(id);
    }
    if (pending.size) {
      const seen = /* @__PURE__ */ new Set();
      const ids = slots.map((node) => {
        const id = node.dataset.messageId;
        if (!id || pending.has(node) && (visibleIds.has(id) || seen.has(id))) return null;
        seen.add(id);
        return id;
      });
      let right = null, left = null;
      const next = new Array(ids.length);
      for (let i = ids.length - 1; i >= 0; i--) {
        next[i] = right;
        if (ids[i]) right = ids[i];
      }
      slots.forEach((node, i) => {
        const id = ids[i];
        if (pending.has(node) && (id || !node.dataset.messageId && left && next[i]))
          gaps.push({ left, id, right: next[i] });
        if (id) left = id;
      });
    }
    return rows;
  }

  // browser/desktop.js
  var observed;
  var changes;
  var sizes;
  var last = 0;
  var lastMove = 0;
  var removed = [];
  var overflow = false;
  var changedSinceRead = true;
  var identityChanged = false;
  var observedStart = false;
  var observedLayout = [];
  var a = new MessengerAdapter();
  function startEvidence(sample) {
    return !!(sample.atBoundary && sample.noLoading && !sample.restricted && sample.earliestTimestamp && (sample.profileHeader || sample.introduction));
  }
  var excluded = "[aria-hidden=true],blockquote,[data-quoted-message]";
  function messageNodes(node) {
    return [...node.querySelectorAll("[data-message-id]")].filter((n) => !n.closest(excluded));
  }
  function adjacentId(node, backwards) {
    while (node && node.nodeType !== 1) node = backwards ? node.previousSibling : node.nextSibling;
    if (!node || node.closest(excluded)) return null;
    if (node.dataset.messageId) return node.dataset.messageId;
    const ids = messageNodes(node);
    return ids.length === 1 ? ids[0].dataset.messageId : null;
  }
  function rememberReplacement(target, oldId) {
    if (!oldId || !observed?.contains(target) || target.parentElement?.closest("[data-message-id]")) return;
    let row = target;
    while (row.parentElement) {
      const parent = row.parentElement;
      const left = adjacentId(row.previousSibling, true), right = adjacentId(row.nextSibling, false);
      if (left && right) {
        remember(left, oldId, right, parent);
        return;
      }
      if (left || right || parent === observed || messageNodes(parent).some((n) => n !== target)) return;
      row = parent;
    }
  }
  function remember(left, id, right, parent) {
    if (!left || !right || !id || id === left || id === right || left === right) return;
    if (removed.length >= 256) overflow = true;
    else if (parent && getComputedStyle(parent).flexDirection === "column-reverse") removed.push([right, id, left]);
    else removed.push([left, id, right]);
  }
  function trackMedia(node, add) {
    if (node.nodeType !== 1 || !sizes) return;
    const track = (el) => add ? sizes.observe(el) : sizes.unobserve(el);
    if (node.matches("img,video,audio")) track(node);
    for (const el of node.querySelectorAll("img,video,audio")) track(el);
  }
  var identityAttrs = /* @__PURE__ */ new Set([
    "data-message-id",
    "data-message-type",
    "data-is-self",
    "data-sender",
    "data-call-type",
    "data-voice-message",
    "data-quoted-message",
    "data-call-duration",
    "data-forwarded",
    "data-edited",
    "hidden",
    "aria-hidden",
    "aria-busy",
    "role"
  ]);
  var rowRoot = '[data-message-id],[role=row],[aria-label*="Message sent"],[aria-label*="\u09AE\u09C7\u09B8\u09C7\u099C \u09AA\u09BE\u09A0\u09BE\u09A8\u09CB"],time[datetime],header,[role=banner],[role=heading],h2,h3,[role=note]';
  var rowEvidence = rowRoot + ",[data-call-type],[data-voice-message],[data-call-duration],[data-forwarded],[data-edited],blockquote,[data-quoted-message],[role=progressbar],[aria-busy=true],img,video,audio,a[href]";
  function affectsCount(r) {
    if (r.type === "characterData") return !!r.target.parentElement?.closest(rowRoot);
    const inRow = !!r.target.closest(rowRoot);
    if (r.type === "attributes") {
      const attr = r.attributeName;
      if (r.oldValue === r.target.getAttribute(attr)) return false;
      if (identityAttrs.has(attr)) return true;
      if (inRow) return true;
      if (attr === "aria-label") return r.target.matches(rowEvidence) || /Message sent|মেসেজ পাঠানো/.test(r.oldValue || "");
      return (attr === "style" || attr === "class") && !!r.target.querySelector(rowEvidence);
    }
    return r.type === "childList" && (inRow || [...r.addedNodes, ...r.removedNodes].some((n) => n.nodeType === 1 && (n.matches(rowEvidence) || n.querySelector(rowEvidence))));
  }
  function recordChanges(records) {
    if (records.length) last = performance.now();
    for (const r of records) {
      if (r.type === "childList") {
        for (const n of r.removedNodes) trackMedia(n, false);
        for (const n of r.addedNodes) trackMedia(n, true);
      }
      if (r.target.closest?.("blockquote,[data-quoted-message]") && r.attributeName !== "data-quoted-message") continue;
      if (affectsCount(r)) changedSinceRead = true;
      if (r.type === "attributes" && r.attributeName === "data-message-id" && r.oldValue !== r.target.dataset.messageId) {
        identityChanged = true;
        rememberReplacement(r.target, r.oldValue);
      }
      if (r.type !== "childList" || !r.removedNodes.length || r.target.closest?.("[data-message-id]")) continue;
      const left = adjacentId(r.previousSibling, true), right = adjacentId(r.nextSibling, false);
      if (!left || !right) continue;
      for (const n of r.removedNodes) {
        if (n.nodeType !== 1) continue;
        for (const el of n.dataset.messageId ? [n] : n.querySelectorAll("[data-message-id]")) {
          if (!el.closest("[aria-hidden=true],[data-quoted-message],blockquote")) remember(left, el.dataset.messageId, right, r.target);
        }
      }
    }
  }
  function detach() {
    if (changes) recordChanges(changes.takeRecords());
    changes?.disconnect();
    sizes?.disconnect();
    changes = sizes = observed = a.scroller = null;
    observedLayout = [];
    changedSinceRead = true;
    overflow = overflow || removed.length > 0;
    removed = [];
  }
  function watch(log) {
    if (observed === log) return;
    if (observed) detach();
    observed = log;
    observedStart = false;
    const mark = () => {
      last = performance.now();
    };
    changes = new MutationObserver(recordChanges);
    changes.observe(log, {
      subtree: true,
      childList: true,
      characterData: true,
      attributes: true,
      attributeOldValue: true,
      attributeFilter: [...identityAttrs, "aria-busy", "src", "aria-label", "href", "alt", "download", "datetime", "style", "class", "role"]
    });
    sizes = new ResizeObserver(mark);
    sizes.observe(log);
    for (const el of log.querySelectorAll("video,img,audio").values()) sizes.observe(el);
    mark();
  }
  function dispose() {
    detach();
    lastMove = last = 0;
    overflow = false;
  }
  function run(q) {
    const here = location.href === "about:blank" ? "https://fixture.invalid/t/test" : location.href.split(/[?#]/)[0].replace(/\/$/, "");
    if (here !== q.thread) {
      dispose();
      return null;
    }
    const cache = a.makeCache();
    const log = a.transcript(cache);
    const block = a.historyBlock(log, cache);
    if (q.action === "guard") {
      if (block !== "None") return block;
      if (!log || observed !== log || !changes) return "Changed";
      recordChanges(changes.takeRecords());
      if (identityChanged || overflow || removed.length) return "Changed";
      if (changedSinceRead) return "Recheck";
      if (a.historyBusy(log, cache)) return "Loading";
      if (observedLayout.some(({ node, hasBox }) => rowHasLayout(node, log, cache) !== hasBox)) return "Recheck";
      if (observedStart && !startEvidence(a.sampleHistory(a.messageScroller(log), log, true, cache))) return "Recheck";
      return "None";
    }
    if (q.action === "check" && (log || block !== "None")) return true;
    if (block !== "None") {
      if (q.action !== "observe") return false;
      if (log && observed !== log) watch(log);
      return {
        route: here,
        block,
        rows: [],
        transient: [],
        gaps: [],
        busy: true,
        callActive: block === "Call",
        bottom: false,
        top: false,
        evidence: false,
        reverse: false
      };
    }
    if (!log) {
      if (observed) detach();
      return null;
    }
    if (q.action === "settled") {
      if (observed !== log) return false;
      recordChanges(changes.takeRecords());
      return performance.now() - Math.max(last, lastMove) >= 130;
    }
    if (q.action === "search") {
      const handle = "__fc" + q.handle;
      state.cursor = q.cursor;
      const info = { phase: "INITIALIZING", done: false, completed: 0, total: 0 };
      const runner = new FirstChatRunner(a, q.options, (u) => {
        if (u.state) info.phase = u.state;
        if (Number.isInteger(u.completed)) info.completed = u.completed;
        if (u.total) info.total = u.total;
      });
      globalThis[handle] = (cmd) => {
        if (cmd === "stop") {
          runner.stop();
          delete globalThis[handle];
          return null;
        }
        if (["retry", "pause", "resume"].includes(cmd)) runner[cmd]();
        return { ...info, cursor: state.cursor };
      };
      runner.run().then((x) => {
        info.done = true;
        info.phase = x.category;
      }).catch(() => {
        info.done = true;
        info.phase = "ERROR";
      });
      return true;
    }
    const box = a.messageScroller(log);
    if (!box) return null;
    const reverse = a.styleOf(box, cache).flexDirection === "column-reverse";
    const range = Math.max(0, box.scrollHeight - box.clientHeight);
    const top = reverse ? -range : 0, end = reverse ? 0 : range;
    if (q.action !== "observe") {
      if (a.historyBusy(log, cache)) return false;
      if (q.action === "restore") {
        if (!Number.isFinite(q.position) || !Number.isFinite(q.height) || q.height <= 0 || Math.abs(box.scrollHeight - q.height) > Math.min(box.clientHeight, q.height * 0.02) || log.matches("[aria-busy=true]")) return false;
        box.scrollTop = Math.max(top, Math.min(end, q.position));
        lastMove = performance.now();
        return true;
      }
      if (q.action === "latest") box.scrollTop = end;
      if (q.action === "careful") box.scrollTop = Math.max(top, box.scrollTop - Math.max(1, box.clientHeight * 0.16));
      if (q.action === "older") box.scrollTop = Math.max(top, box.scrollTop - Math.max(1, box.clientHeight * (performance.now() - last < 250 ? 0.32 : 0.55)));
      if (q.action === "backtrack") box.scrollTop = Math.min(end, box.scrollTop + Math.max(1, box.clientHeight * 0.27));
      lastMove = performance.now();
      return true;
    }
    watch(log);
    const sample = a.sampleHistory(box, log, true, cache);
    const gaps = [];
    observedLayout = [];
    const rows = readBatch(log, gaps, reverse ? box : null, observedLayout, cache).map((x) => {
      const c = classifyMessageRecord(x);
      const explicit = ["photo", "video", "audio", "voice", "sticker", "gif", "file", "link", "post", "reel", "reply", "forwarded", "edited", "attachment", "audio-call", "video-call", "missed-call", "reaction", "system", "unsent", "deleted"];
      const kind = !c.countable && c.eventKind !== "system" ? c.eventKind : explicit.includes(x.type) ? x.type : x.hint ?? (c.countable ? c.kind === "text" && /^[\p{Extended_Pictographic}\p{Emoji_Modifier}\u200d\ufe0f\s]+$/u.test(x.content) ? "emoji" : c.kind : c.eventKind);
      return { id: x.id, photoCount: x.photoCount, sender: x.sender, mine: x.sender === "You", time: x.timestamp ? String(x.timestamp) : null, kind, text: q.logText ? x.content : null, media: x.media ?? x.type };
    });
    recordChanges(changes.takeRecords());
    changedSinceRead = false;
    identityChanged = false;
    observedStart = startEvidence(sample);
    const busy = gaps.length > 0 || !sample.noLoading || log.matches("[aria-busy=true]");
    const transient = busy ? [] : removed.splice(0);
    const lost = overflow;
    if (!busy) overflow = false;
    return {
      route: here,
      rows,
      transient,
      lost,
      gaps,
      gapOnly: gaps.length > 0 && sample.noLoading && !log.matches("[aria-busy=true]"),
      bottom: Math.abs(box.scrollTop - end) < 3,
      top: Math.abs(box.scrollTop - top) < 3,
      evidence: observedStart,
      position: box.scrollTop,
      height: box.scrollHeight,
      callActive: false,
      busy,
      reverse
    };
  }
  return __toCommonJS(desktop_exports);
})();
