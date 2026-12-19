using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using OpenUtau.Api;
using OpenUtau.Core.G2p;
using OpenUtau.Core.Ustx;

namespace OpenUtau.Plugin.Builtin {
    [Phonemizer("Korean Diphone Phonemizer", "Kor Diphone", "Cadlaxa", language: "Diphone")]
    // sandhi rules are handled by the yaml itself
    public class KoreanDiphonePhonemizer : ArpasingPlusPhonemizer {
        protected override string YamlFileName => "Diphone/kor.yaml";

        // Revised Romanization tables matching Unicode Hangul order (U+AC00..U+D7A3)
        private static readonly string[] HangulInitials = {
            "g", "kk", "n", "d", "tt", "r", "m", "b", "pp", "s",
            "ss", "", "j", "jj", "ch", "k", "t", "p", "h"
        };

        private static readonly string[] HangulVowels = {
            "a", "ae", "ya", "yae", "eo", "e", "yeo", "ye", "o", "wa",
            "wae", "oe", "yo", "u", "wo", "we", "wi", "yu", "eu", "ui", "i"
        };

        // Phonetic coda values for batchim (final consonants)
        private static readonly string[] HangulFinals = {
            "",    // 0:  none
            "gx",   // 1:  ㄱ
            "kk",  // 2:  ㄲ
            "gs",  // 3:  ㄳ
            "n",   // 4:  ㄴ
            "nj",  // 5:  ㄵ
            "nh",  // 6:  ㄶ
            "dd",   // 7:  ㄷ
            "l",   // 8:  ㄹ
            "lg",  // 9:  ㄺ
            "lm",  // 10: ㄻ
            "lb",  // 11: ㄼ
            "ls",  // 12: ㄽ
            "ltx", // 13: ㄾ
            "lph", // 14: ㄿ
            "lh",  // 15: ㅀ
            "m",   // 16: ㅁ
            "bx",   // 17: ㅂ
            "bs",  // 18: ㅄ
            "s",   // 19: ㅅ
            "ss",  // 20: ㅆ
            "ng",  // 21: ㅇ
            "j",   // 22: ㅈ
            "ch",  // 23: ㅊ
            "kh",  // 24: ㅋ
            "tx",  // 25: ㅌ
            "ph",  // 26: ㅍ
            "h"    // 27: ㅎ
        };

        // Standalone compatibility Jamo consonants (U+3131..U+314E)
        private static readonly string[] CompatConsonants = {
            "g", "kk", "gs", "n", "nj", "nh", "d", "tt", "r", "lg",
            "lm", "lb", "ls", "ltx", "lph", "lh", "m", "b", "pp", "bs",
            "s", "ss", "ng", "j", "jj", "ch", "k", "t", "p", "h"
        };

        private readonly string[] sortedConsonants;
        private readonly string[] sortedVowels;

        public KoreanDiphonePhonemizer() {
            // Adjust these arrays to match the exact symbols in Diphone/kor.yaml
            this.vowels = new string[] {
                "a", "ae", "ya", "yae", "eo", "e", "yeo", "ye",
                "o", "wa", "wae", "oe", "yo",
                "u", "wo", "we", "wi", "yu",
                "eu", "ui", "i"
            };
            this.consonants = new string[] {
                "ltx", "lph",
                "gs", "nj", "nh", "lg", "lm", "lb", "ls", "lh", "bs",
                "kh", "tx", "ph",
                "kk", "tt", "pp", "ss", "jj", "ch", "ng",
                "g", "n", "d", "r", "l", "m", "b", "s", "j", "k", "t", "p", "h", "gx", "dd", "bx"
            };
            this.diphthongTails = new Dictionary<string, string>();

            sortedConsonants = this.consonants.OrderByDescending(c => c.Length).ToArray();
            sortedVowels = this.vowels.OrderByDescending(v => v.Length).ToArray();
        }

        protected override string[] GetVowels() => vowels;
        protected override string[] GetConsonants() => consonants;
        protected override string GetDictionaryName() => "";
        protected override IG2p[] GetBaseG2ps() => Array.Empty<IG2p>();

        public static string RomanizeKorean(string text) {
            if (string.IsNullOrEmpty(text)) {
                return text ?? string.Empty;
            }

            var sb = new StringBuilder(text.Length * 2);
            foreach (char ch in text) {
                if (ch >= 0xAC00 && ch <= 0xD7A3) {
                    int index = ch - 0xAC00;
                    int initial = index / 588;          // 21 * 28
                    int medial = (index % 588) / 28;
                    int final = index % 28;

                    sb.Append(HangulInitials[initial]);
                    sb.Append(HangulVowels[medial]);
                    sb.Append(HangulFinals[final]);
                } else if (ch >= 0x3131 && ch <= 0x314E) {
                    sb.Append(CompatConsonants[ch - 0x3131]);
                } else if (ch >= 0x314F && ch <= 0x3163) {
                    sb.Append(HangulVowels[ch - 0x314F]);
                } else {
                    sb.Append(ch);
                }
            }
            return sb.ToString();
        }

        protected override string[] GetSymbols(Note note) {
            string[] original = base.GetSymbols(note);
            if (original == null || original.Length == 0) {
                string rawLyric = note.lyric ?? string.Empty;
                string[] romanizedArray = Romanize(new[] { rawLyric });
                string lyric = (romanizedArray != null && romanizedArray.Length > 0 && romanizedArray[0] != null)
                    ? romanizedArray[0].ToLowerInvariant()
                    : rawLyric.ToLowerInvariant();

                List<string> fallbackSplit = new List<string>();
                int ii = 0;
                while (ii < lyric.Length) {
                    string match = null;

                    foreach (var cons in sortedConsonants) {
                        if (ii + cons.Length <= lyric.Length &&
                            string.Compare(lyric, ii, cons, 0, cons.Length, StringComparison.Ordinal) == 0) {
                            match = cons;
                            break;
                        }
                    }

                    if (match == null) {
                        foreach (var vow in sortedVowels) {
                            if (ii + vow.Length <= lyric.Length &&
                                string.Compare(lyric, ii, vow, 0, vow.Length, StringComparison.Ordinal) == 0) {
                                match = vow;
                                break;
                            }
                        }
                    }

                    if (match != null) {
                        fallbackSplit.Add(match);
                        ii += match.Length;
                    } else {
                        fallbackSplit.Add(lyric[ii].ToString());
                        ii++;
                    }
                }

                original = fallbackSplit.ToArray();
            }

            List<string> finalProcessedPhonemes = new List<string>(original.Length);
            foreach (string s in original) {
                switch (s) {
                    default:
                        finalProcessedPhonemes.Add(s);
                        break;
                }
            }
            return finalProcessedPhonemes.ToArray();
        }

        public static Note[] ChangeLyric(Note[] group, string lyric) {
            var oldNote = group[0];
            group[0] = new Note {
                lyric = lyric,
                phoneticHint = oldNote.phoneticHint,
                tone = oldNote.tone,
                position = oldNote.position,
                duration = oldNote.duration,
                phonemeAttributes = oldNote.phonemeAttributes,
            };
            return group;
        }

        protected virtual string[] Romanize(IEnumerable<string> lyrics) {
            return lyrics?.Select(RomanizeKorean).ToArray() ?? Array.Empty<string>();
        }

        protected void RomanizeNotes(Note[][] groups) {
            if (groups == null || groups.Length == 0) {
                return;
            }
            string[] resultLyrics = Romanize(groups.Select(group => group.Length > 0 ? group[0].lyric : string.Empty));
            int count = Math.Min(groups.Length, resultLyrics.Length);
            for (int i = 0; i < count; i++) {
                if (groups[i].Length > 0) {
                    ChangeLyric(groups[i], resultLyrics[i]);
                }
            }
        }

        public override void SetUp(Note[][] groups, UProject project, UTrack track) {
            RomanizeNotes(groups);
            base.SetUp(groups, project, track);
        }
    }
}
