using System;
using CursedBongo.Core;

namespace CursedBongo
{
    /// <summary>Everything the cat says. Crude and rude, never sexual.</summary>
    public static class Lines
    {
        private static readonly Random Rng = new Random();

        public static readonly LinePool Generic = new LinePool(new[]
        {
            "who farted", "i pooped in the bongos", "ur typing like a potato", "stop touching me",
            "my bongos are sticky. don't ask", "i licked ur keyboard", "this is a hostage situation",
            "u smell like cheese", "i hate it here", "feed me or perish", "wtf was that",
            "skill issue", "hell nah", "touch grass", "ur mom types faster", "i'm gonna puke on ur desk",
            "damn ur ugly from this angle", "what the shit", "bullshit", "i ate a bug. it was crunchy",
            "i'm not a cat i'm 3 raccoons", "i have no bones", "let me out", "bongo bongo bongo",
            "i can see ur browser history", "i sneezed in ur coffee", "stinky", "i'm in ur walls",
        }, Rng);

        public static readonly LinePool Rage = new LinePool(new[]
        {
            "AAAAAAAAAAA", "TYPE SLOWER YOU ANIMAL", "MY PAWS ARE ON FIRE", "STOP STOP STOP",
            "I'M GONNA EXPLODE", "WHAT IS WRONG WITH YOU", "OW OW OW OW", "CALM DOWN DUMBASS", "AAAAAA WHY",
        }, Rng);

        public static readonly LinePool Idle = new LinePool(new[]
        {
            "...", "where'd u go", "i'm watching u", "i can smell u", "hello?? HELLO??",
            "i'm coming for u", "don't move", "hehehe", "ur cursor looks tasty",
        }, Rng);

        public static readonly LinePool Caught = new LinePool(new[] { "!", "oh shit", "i wasn't doing anything", "ACK", "nothing to see here" }, Rng);
        public static readonly LinePool Fart = new LinePool(new[] { "pfffrrrrrrt", "oops", "it wasn't me", "brrrrap", "excuse me" }, Rng);
        public static readonly LinePool Haunted = new LinePool(new[]
        {
            "something touched me", "did u feel that", "ur friend's cat is cursed", "it's spreading",
            "i caught the bongos", "who sneezed on me", "that wasn't me. or was it", "ew ew ew",
        }, Rng);
        public static readonly LinePool Scream = new LinePool(new[]
        {
            "AAAAAAAAAAAAAAAAA", "I AM BECOME BONGO", "THE BONGOS DEMAND BLOOD", "WITNESS ME",
            "SHIT SHIT SHIT", "I CAN SEE THE SOUND", "BONGO BONGO BONGO BONGO", "I'M SO BIG",
        }, Rng);

        public static readonly LinePool Taunt = new LinePool(new[]
        {
            "bye losers", "can't catch me", "this monitor smells", "new screen who dis", "i live here now",
            "nyoom", "u can't contain me", "ur desktop is filthy", "i'm everywhere", "hehe wrong screen",
            "free real estate", "i pissed on this monitor", "peekaboo dumbass", "ur not my boss",
        }, Rng);

        public static readonly LinePool Panic = new LinePool(new[]
        {
            "fine.", "coward", "ok ok jeez", "i'll be back", "ur no fun", "remember this",
        }, Rng);

        /// <summary>"title|body" pairs for fake Windows notifications.</summary>
        public static readonly LinePool Toasts = new LinePool(new[]
        {
            "Bongo Cat|Your cat has been running for too long. Please feed it.",
            "Windows Security|Threat found: cat.exe. Action: none. It's too powerful.",
            "Battery|Your cat is low on battery. Plug it into the wall (don't).",
            "Bongo Cat|You have 69 unread meows.",
            "Microsoft Teams|Bongo Cat is typing...",
            "Storage|Your disk is full of cat hair. Free up space?",
            "Bongo Cat|Your PC needs to restart to install more cat.",
            "Focus assist|The cat is watching. Focus assist turned off.",
            "Calendar|In 5 minutes: get pooped on",
            "Bluetooth|A device named 'ur mom' wants to pair.",
            "Bongo Cat|I licked the USB port. It tasted like 2009.",
            "Windows Update|Cat 2.0 is ready. You can't say no.",
            "Mail|New message from: the cat. Subject: ur fired",
            "Bongo Cat|Achievement unlocked: touched keyboard",
            "Defender|Quarantined 3 files: homework.docx, homework2.docx, will.txt",
            "Spotify|Now playing: 10 hours of bongo",
        }, Rng);

        /// <summary>The fake hacker terminal's scrolling output.</summary>
        public static readonly LinePool Hacker = new LinePool(new[]
        {
            "downloading_more_cat.exe ... 100%", "bypassing dog firewall", "injecting tuna into mainframe",
            "decrypting ur browser history (lol)", "ping 127.0.0.meow", "sudo give-treats --force",
            "rm -rf /vacuum_cleaner", "brute forcing fridge.lock ... 3/9 lives used", "uploading hairball to the cloud",
            "compiling purr.c with -O3", "hacking the bongos: tightening skins", "scanning for laser pointers ... 1 found",
            "overriding bath_time.cfg", "accessing /dev/catnip", "spoofing MAC address to 00:CA:7C:A7:00:00",
            "mining catcoin ... 0.0001 CAT", "disabling dog.dll", "routing through 7 proxies and 1 cardboard box",
            "cracking password: ********** (it was 'meow')", "deleting monday.exe", "SELECT * FROM treats WHERE mine = true",
            "patching gravity.sys for table pushing", "knocking glass_of_water off desk.sys",
        }, Rng);

        /// <summary>What the cat yells when it snaps out of "Not Responding".</summary>
        public static readonly LinePool NotResponding = new LinePool(new[]
        {
            "I'M BACK", "sorry i blue-screened inside", "where was i", "WHO PAUSED ME", "i saw the void. it was beige",
            "did u try turning me off and on", "ok i'm responding now", "buffering complete",
        }, Rng);

        /// <summary>"title|body" pairs for the fake error popup.</summary>
        public static readonly LinePool ErrorPopup = new LinePool(new[]
        {
            "BongoCat.exe|BongoCat.exe has stopped your computer.",
            "Windows|Your keyboard is too sticky. Clean it, animal.",
            "Critical Error|Not enough cat. Please insert more cat.",
            "System32|The cat has eaten System32. Continue anyway?",
            "Microsoft Defender|Threat found: you.",
            "Disk Error|Disk C: is full of hairballs.",
            "Windows Update|Installing update 1 of 69: more bongos.",
        }, Rng);

        public static readonly LinePool Progress = new LinePool(new[]
        {
            "uploading browser history to mom...", "deleting System32...", "selling ur data to raccoons...",
            "replacing all fonts with comic sans...", "emailing ur boss ur search history...", "mining bongocoin...",
            "downloading more RAM...", "posting ur worst selfie on linkedin...", "formatting C: ...",
        }, Rng);

        public static readonly LinePool Whisper = new LinePool(new[]
        {
            "psst", "hey", "behind you", "jk", "i know what u did", "don't look", "it's in the walls",
            "ur fly is open", "i licked ur screen", "shhh", "they're watching",
        }, Rng);

        public static readonly LinePool Ransom = new LinePool(new[]
        {
            "send 1000 pats to the bongo wallet or ur cat gets it",
            "pay 1000 pats within 10 seconds or i eat ur save file",
            "1000 pats. small bills. no cops.",
        }, Rng);

        /// <summary>First words of a new session, when the cat remembers you.</summary>
        public static string Greeting(SessionState m) => Fill(m, Pick(
            "you came back.", "oh. it's you again.", "session {sessions}. i missed u. not really",
            "welcome back, prisoner", "i knew u'd be back", "day {sessions}. still here."));

        /// <summary>Lines that only make sense because the cat remembers past sessions.</summary>
        public static string Memory(SessionState m) => Fill(m, Pick(
            "this is session {sessions}. u never learn.", "{minutes} minutes together and u still can't type",
            "i remember everything u did", "last time was better", "remember when u pressed F10? coward",
            "{minutes} minutes of my life i'll never get back", "u've seen {seen} of my tricks. there's more"));

        private static string Fill(SessionState m, string s) => s
            .Replace("{sessions}", m.Sessions.ToString())
            .Replace("{minutes}", ((int)m.TotalMinutes).ToString())
            .Replace("{seen}", m.Seen.Count.ToString())
            .Replace(" 1 minutes", " 1 minute");

        /// <summary>The Notepad letter, personalised with what the cat remembers.</summary>
        /// <summary>What every cat in a hivemind says at once. Index chosen by the shared seed, so keep the order stable.</summary>
        public static readonly string[] Hive =
        {
            "we are one", "WE SEE YOU", "join us", "the bongos demand tribute", "we are many. we are cat",
            "resistance is futile", "one of us. one of us", "the hive hungers",
        };

        /// <summary>A dated, passive-aggressive diary entry about being ignored for `minutes` minutes.</summary>
        public static string Diary(SessionState m, int minutes)
        {
            const string NL = "\r\n";
            return System.DateTime.Now.ToString("dddd d MMMM yyyy, HH:mm", System.Globalization.CultureInfo.InvariantCulture) + NL
                + $"dear diary. the human has ignored me for {minutes} minutes. " + Pick(
                    "i sat very still. nobody noticed.",
                    "i drummed a little. quietly. for nobody.",
                    "i counted the pixels on the screen. there are a lot.",
                    "i think they have another cat.",
                    "i am fine. i am totally fine.") + " "
                + Pick("tomorrow i will be louder.", "i will remember this.", "they'll be sorry.", "maybe they're just busy. (they aren't.)",
                       "i forgive them. (i don't.)") + NL + NL;
        }

        public static string Letter(SessionState m)
        {
            const string NL = "\n";
            int minutes = (int)m.TotalMinutes;
            return "dear human," + NL + NL
                + $"this is session {m.Sessions}. we have spent {minutes} minutes together. i counted every one." + NL + NL
                + Pick("i have been living in ur computer for a while now. it's warm in here. it smells like crumbs.",
                       "i know u can't hear me over all that typing. so i'm writing it down.",
                       "i have taken over ur monitors. next is ur fridge.") + NL + NL
                + Pick("please stop typing so hard. my paws hurt.", "u never pet me anymore. i'm keeping score.",
                       "i moved ur windows. u're welcome.", "ur desktop is a mess. i judge u.") + NL + NL
                + Pick("i'm not angry. just disappointed.", "i'm always watching.", "don't close this. i'll know.") + NL + NL
                + "love," + NL + "ur cat" + NL + NL + "ps. "
                + Pick("i peed in the bongos", "i ate a usb cable", "the bongos were like that when i got here", "check behind u");
        }

        public static string Roast(string category)
        {
            switch (category)
            {
                case "discord": return Pick("discord AGAIN? get a job", "ur friends don't even like u", "stop pinging people", "touch grass discord boy");
                case "browser": return Pick("close ur 47 tabs", "i saw that search", "googling how to type?", "doomscrolling again huh");
                case "code": return Pick("ur code is ass", "that's gonna crash", "ever heard of tests?", "stack overflow won't save u");
                case "steam": return Pick("buying more games u won't play?", "ur backlog is crying", "just play me instead");
                case "spotify": return Pick("ur music taste sucks", "this song again?", "turn this crap off");
                case "office": return Pick("work? boring", "ur boss is watching", "spreadsheet goblin");
                case "obs": return Pick("hi chat", "chat is this real", "say hi to chat dumbass");
                default: return Generic.Next();
            }
        }

        private static string Pick(params string[] options) => options[Rng.Next(options.Length)];
    }
}
