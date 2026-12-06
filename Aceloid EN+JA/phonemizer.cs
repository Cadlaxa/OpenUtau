using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Classic;
using Microsoft.VisualBasic;
using OpenUtau.Api;
using OpenUtau.Classic;
using OpenUtau.Core.Format.MusicXMLSchema;
using OpenUtau.Core.G2p;
using OpenUtau.Core.Ustx;
using Serilog;
using WanaKanaNet;
using YamlDotNet.Core.Tokens;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace OpenUtau.Plugin.Builtin {
    [Phonemizer("Aceloid EN+JA Phonemizer", "Aceloid EN+JA", "Cadlaxa", language: "EN")]
    public class aceloid : SyllableBasedPhonemizer {
        protected override string YamlFileName => "aceloid-en+ja.yaml";
        protected override string YamlVersion => "1.2";
        protected override byte[] YamlTemplate => Aceloid_EN_JA.Resource1.aceloid_en_ja;
        public aceloid() {
            this.vowels = new string[] {
                "aa", "ax", "ae", "ah", "ao", "aw", "ay", "eh", "er", "ey", "ih", "iy", "ow", "oy", "uh", "uw", "a", "e", "i", "o", "u", "ai", "ei", "oi", "au", "ou", "ix", "ux"
            };
            this.consonants = "b,ch,d,dh,dr,dx,f,g,hh,jh,k,l,m,n,ng,nG,p,q,r,rx,rh,s,sh,t,th,tr,v,w,y,z".Split(',');
        }
        private static readonly Dictionary<string, string> hiraToRoma = new Dictionary<string, string> {
            {"りゃ","rxya"}, {"りぇ","rxye"}, {"りゅ","rxyu"}, {"りょ","rxyo"},
            {"ぴゃ","pya"}, {"ぴぇ","pye"}, {"ぴゅ","pyu"}, {"ぴょ","pyo"},
            {"ふゃ","fya"}, {"ふゅ","fyu"}, {"ふぇ","fe"},
            {"ぎゃ","gya"}, {"ぎゅ","gyu"}, {"ぎぇ","gye"}, {"ぎょ","gyo"},
            {"ひゃ","hya"}, {"ひゅ","hyu"}, {"ひぇ","hye"}, {"ひょ","hyo"},
            {"きゃ","kya"}, {"きぇ","kye"}, {"きゅ","kyu"}, {"きょ","kyo"},
            {"びゃ","bya"}, {"びゅ","byu"}, {"びぇ","bye"}, {"びょ","byo"},
            {"にゃ","nya"}, {"にゅ","nyu"}, {"にぇ","nye"}, {"にょ","nyo"},
            {"みゃ","mya"}, {"みゅ","myu"}, {"みぇ","mye"}, {"みょ","myo"},
            {"てぃ","ti"}, {"てゅ","tyu"}, {"てぇ","tye"}, {"てょ","tyo"}, {"てゃ","tya"},
            {"でぃ","di"}, {"でゅ","dyu"}, {"でぇ","dye"}, {"でょ","dyo"}, {"でゃ","dya"},
            {"づぁ","dza"}, {"ぢぇ","dze"}, {"づぉ","dzo"},
            {"づ","dzu"}, {"ぢ","dzi"},
            {"か","ka"}, {"き","ki"}, {"く","ku"}, {"け","ke"}, {"こ","ko"},
            {"た","ta"}, {"とぅ","tu"}, {"て","te"}, {"と","to"},
            {"ど","do"}, {"だ","da"}, {"どぅ","du"}, {"で","de"},
            {"つぁ","tsa"}, {"つぃ","tsi"}, {"つぇ","tse"}, {"つぉ","tso"}, {"つ","tsu"},
            {"さ","sa"}, {"すぃ","si"}, {"す","su"}, {"せ","se"}, {"そ","so"},
            {"ふぁ","fa"}, {"ふぃ","fi"}, {"ふょ","fyo"}, {"ふぉ","fo"}, {"ふ","fu"},
            {"が","ga"}, {"ぎ","gi"}, {"ぐ","gu"}, {"げ","ge"}, {"ご","go"},
            {"じゃ","ja"}, {"じゅ","ju"}, {"じぇ","je"}, {"じょ","jo"}, {"じ","ji"},
            {"ざ","za"}, {"ずぃ","zi"}, {"ず","zu"}, {"ぜ","ze"}, {"ぞ","zo"},
            {"ヴぁ","va"}, {"ヴぃ","vi"}, {"ヴぇ","ve"}, {"ヴぉ","vo"}, {"ヴ","vu"},
            {"ば","ba"}, {"び","bi"}, {"ぶ","bu"}, {"べ","be"}, {"ぼ","bo"},
            {"ぱ","pa"}, {"ぴ","pi"}, {"ぷ","pu"}, {"ぺ","pe"}, {"ぽ","po"},
            {"な","na"}, {"に","ni"}, {"ぬ","nu"}, {"ね","ne"}, {"の","no"},
            {"ま","ma"}, {"み","mi"}, {"む","mu"}, {"め","me"}, {"も","mo"},
            {"ら","rxa"}, {"り","rxi"}, {"る","rxu"}, {"れ","rxe"}, {"ろ","rxo"},
            {"わ","wa"},
            {"うぃ","wi"}, {"うぅ","wu"}, {"うぇ","we"}, {"を","wo"},
            {"や","ya"}, {"ゆ","yu"}, {"いぇ","ye"}, {"よ","yo"}, {"いぃ","yi"},
            {"しゃ","sha"}, {"しゅ","shu"}, {"しぇ","she"}, {"しょ","sho"}, {"し","shi"},
            {"ちゃ","cha"}, {"ちゅ","chu"}, {"ちぇ","che"}, {"ちょ","cho"}, {"ち","chi"},
            {"は","ha"}, {"ひ","hi"}, {"へ","he"}, {"ほぅ","hu"}, {"ほ","ho"},
            {"あ","a"}, {"い","i"}, {"う","u"}, {"え","e"}, {"お","o"},
            {"ん","N"}
        };

        protected override string[] GetVowels() => vowels;
        protected override string[] GetConsonants() => consonants;
        protected override string GetDictionaryName() => "";
        protected override bool EnablePhonemeTokenization => true;

        // For banks with missing vowels
        private readonly Dictionary<string, string> missingVphonemes = "ax=ah,aa=ah,ae=ah,iy=ih,uh=uw,ix=ih,ux=uh,oh=ao,eu=uh,oe=ax,uy=uw,yw=uw,yx=iy,wx=uw,ea=eh,ia=iy,oa=ao,ua=uw,R=-,N=n,mm=m,ll=l".Split(',')
                .Select(entry => entry.Split('='))
                .Where(parts => parts.Length == 2)
                .Where(parts => parts[0] != parts[1])
                .ToDictionary(parts => parts[0], parts => parts[1]);

        // For banks with missing custom consonants
        private readonly Dictionary<string, string> missingCphonemes = "nx=n,tx=t,dx=d,zh=sh,z=s,ng=n,cl=q,vf=q,dd=d,lx=l".Split(',')
                .Select(entry => entry.Split('='))
                .Where(parts => parts.Length == 2)
                .Where(parts => parts[0] != parts[1])
                .ToDictionary(parts => parts[0], parts => parts[1]);
        private bool vc_FallBack = false;
        private bool phoneticHint = false;

        private readonly Dictionary<string, string> vcFallBacks =
            new Dictionary<string, string>() {
                {"aw","uw"},
                {"ow","uw"},
                {"uh","uw"},
                {"ay","iy"},
                {"ey","iy"},
                {"oy","iy"},
                {"aa","ah"},
                {"ae","ah"},
                {"ao","ah"},
                //{"eh","ah"},
                //{"er","ah"},
            };

        private readonly Dictionary<string, string> vcVowelFallbacks =
            new Dictionary<string, string>() {
                {"ai", "i"},
                {"ei", "i"},
                {"oi", "i"},
                {"au", "u"},
                {"ou", "u"},
                {"ay", "i"},
                {"ey", "i"},
                {"oy", "i"},
                {"aw", "u"},
                {"ow", "u"},

                {"aa", "a"},
                {"ah", "a"},
                {"ax", "a"},
                {"ae", "e"},
                {"ao", "o"},
                {"eh", "e"},
                {"uh", "u"},
                {"uw", "u"},
                {"ih", "i"},
                {"ux", "u"},
            };

        private string GetVcVowel(string vowel) {
            if (string.IsNullOrEmpty(vowel)) return vowel;
            if (diphthongTails != null && diphthongTails.TryGetValue(vowel, out var tail)) return tail;
            if (vcVowelFallbacks.TryGetValue(vowel, out var fb)) return fb;
            return vowel;
        }

        private string ResolveVcAlias(string primary, string fallback, int tone) {
            if (HasOto(primary, tone)) return primary;
            if (!string.Equals(primary, fallback, StringComparison.Ordinal)) {
                if (HasOto(fallback, tone)) return fallback;
                string validFallback = ValidateAlias(fallback, tone);
                if (HasOto(validFallback, tone)) return validFallback;
            }
            string validPrimary = ValidateAlias(primary, tone);
            if (HasOto(validPrimary, tone)) return validPrimary;
            return primary;
        }

        private readonly string[] RomajiException = { "a", "e", "i", "o", "u" };

        protected override string[]? GetSymbols(Note note) {
            string[]? original = base.GetSymbols(note);
            phoneticHint = !string.IsNullOrEmpty(note.phoneticHint);
            if (original == null) {
                // Normalize lyric
                string lyric = note.lyric.Trim().ToLowerInvariant();
                string romaji = "";

                // Detect Hiragana / Katakana
                if (Regex.IsMatch(lyric, @"\p{IsHiragana}+")) {
                    // Try matching longest Hiragana substrings in your dictionary
                    int ja = 0;
                    while (ja < lyric.Length) {
                        string match = null;
                        // Match longer combos first
                        foreach (var kv in hiraToRoma.OrderByDescending(k => k.Key.Length)) {
                            if (ja + kv.Key.Length <= lyric.Length && lyric.Substring(ja, kv.Key.Length) == kv.Key) {
                                match = kv.Key;
                                romaji += kv.Value;
                                ja += kv.Key.Length;
                                break;
                            }
                        }
                        if (match == null) {
                            // No match → fallback to Wanakana conversion for that character
                            romaji += WanaKana.ToRomaji(lyric[ja].ToString());
                            ja++;
                        }
                    }
                } else if (Regex.IsMatch(lyric, @"\p{IsKatakana}+")) {
                    // Katakana → use Wanakana
                    romaji = WanaKana.ToRomaji(lyric);
                } else {
                    // Fallback for other text
                    romaji = lyric;
                }

                // Split Romaji into consonant/vowel sequence
                List<string> split = new List<string>();
                int ii = 0;
                while (ii < romaji.Length) {
                    string match = null;

                    // Try matching consonants first (longest first)
                    foreach (var cons in consonants.OrderByDescending(c => c.Length)) {
                        if (romaji.Substring(ii).StartsWith(cons)) {
                            match = cons;
                            split.Add(cons);
                            ii += cons.Length;
                            break;
                        }
                    }

                    if (match != null) continue;

                    // Then vowels
                    foreach (var vow in vowels.OrderByDescending(v => v.Length)) {
                        if (romaji.Substring(ii).StartsWith(vow)) {
                            match = vow;
                            split.Add(vow);
                            ii += vow.Length;
                            break;
                        }
                    }

                    // If no match, just add raw character
                    if (match == null) {
                        split.Add(romaji[ii].ToString());
                        ii++;
                    }
                }
                original = split.ToArray();
            }
            List<string> finalProcessedPhonemes = new List<string>();

            // SPLITS UP DR AND TR
            string[] tr = new[] { "tr" };
            string[] dr = new[] { "dr" };

            foreach (string s in original) {
                switch (s) {
                    case var str when dr.Contains(str) && !HasOto($"{str} {vowels}", note.tone) && !HasOto($"ay {str}", note.tone):
                        finalProcessedPhonemes.AddRange(new string[] { "d", s[1].ToString() });
                        break;
                    case var str when tr.Contains(str) && !HasOto($"{str} {vowels}", note.tone) && !HasOto($"ay {str}", note.tone):
                        finalProcessedPhonemes.AddRange(new string[] { "t", s[1].ToString() });
                        break;
                    default:
                        finalProcessedPhonemes.Add(s);
                        break;
                }
            }
            return finalProcessedPhonemes.ToArray();
        }

        protected override IG2p[] GetBaseG2ps() {
            return new IG2p[] { new ArpabetPlusG2p() };
        }

        public override void SetSinger(USinger? singer) {
            base.SetSinger(singer);

            if (this.singer != null && this.singer.Loaded) {

                consExceptions.Clear();
                if (stop != null) consExceptions.AddRange(stop);
                if (tap != null) consExceptions.AddRange(tap);

                consExceptions = consExceptions.Distinct().ToList();
            }
        }

        private static readonly Dictionary<string, string> romaToHira = hiraToRoma.ToDictionary(kvp => kvp.Value, kvp => kvp.Key);
        private static readonly int maxRomajiLen = romaToHira.Keys.Max(k => k.Length);

        private string ToHiragana(string alias, int tone) {
            if (string.IsNullOrEmpty(alias))
                return alias;

            var sb = new StringBuilder();
            int i = 0;

            while (i < alias.Length) {
                bool matched = false;
                int maxLen = Math.Min(maxRomajiLen, alias.Length - i);

                for (int len = maxLen; len >= 1; len--) {
                    string sub = alias.Substring(i, len);

                    if (romaToHira.TryGetValue(sub, out string kana) ||
                        romaToHira.TryGetValue(sub.ToLowerInvariant(), out kana)) {
                        sb.Append(kana);
                        i += len;
                        matched = true;
                        break;
                    }
                }

                if (!matched) {
                    sb.Append(alias[i]);
                    i++;
                }
            }

            return sb.ToString();
        }

        protected override List<string> ProcessSyllable(Syllable syllable) {
            syllable.prevV = tails.Contains(syllable.prevV) ? "" : syllable.prevV;
            var replacedPrevV = ReplacePhoneme(syllable.prevV, syllable.tone);
            var prevV = string.IsNullOrEmpty(replacedPrevV) ? "" : replacedPrevV;
            string[] cc = syllable.cc.Select(c => ReplacePhoneme(c, syllable.tone)).ToArray();
            string v = ReplacePhoneme(syllable.v, syllable.vowelTone);
            List<string> vowels = new List<string> { v };
            string basePhoneme;
            var phonemes = new List<string>();
            var lastC = cc.Length - 1;
            var firstC = 0;
            string[] CurrentWordCc = syllable.CurrentWordCc.Select(c => ReplacePhoneme(c, syllable.tone)).ToArray();
            string[] PreviousWordCc = syllable.PreviousWordCc.Select(c => ReplacePhoneme(c, syllable.tone)).ToArray();
            int prevWordConsonantsCount = syllable.prevWordConsonantsCount;

            // For VC Fallback phonemes
            foreach (var entry in vcFallBacks) {
                if (!HasOto($"{entry.Key} {cc}", syllable.tone) || (!HasOto($"ao {cc}", syllable.tone))) {
                    vc_FallBack = true;
                }
            }

            // STARTING V
            var vH = ToHiragana(v, syllable.vowelTone);
            if (syllable.IsStartingV) {
                var startingV = AliasFormat(v, "startingV", syllable.vowelTone, "");
                var startingVH = AliasFormat(vH, "startingV", syllable.vowelTone, "");

                if (HasOto(startingV, syllable.vowelTone) || HasOto(ValidateAlias(startingV, syllable.vowelTone), syllable.vowelTone) ||
                    HasOto($"- {v}", syllable.vowelTone) || HasOto(ValidateAlias($"- {v}", syllable.vowelTone), syllable.vowelTone)) {
                    basePhoneme = startingV;
                } else if (HasOto(startingVH, syllable.vowelTone) || HasOto(ValidateAlias(startingVH, syllable.vowelTone), syllable.vowelTone) ||
                           HasOto($"- {vH}", syllable.vowelTone) || HasOto(ValidateAlias($"- {vH}", syllable.vowelTone), syllable.vowelTone)) {
                    basePhoneme = startingVH;
                } else if (HasOto(vH, syllable.vowelTone) || HasOto(ValidateAlias(vH, syllable.vowelTone), syllable.vowelTone)) {
                    basePhoneme = vH;
                } else {
                    basePhoneme = v;
                }
            // [V V] or [V C][C V]/[V]
            } else if (syllable.IsVV) {
                if (!CanMakeAliasExtension(syllable)) {
                    string HprevV = GetVcVowel(prevV);
                    string vvSpace = $"{prevV} {v}";
                    string vvNoSpace = $"{prevV}{v}";
                    string vvH = $"{HprevV} {ToHiragana(v, syllable.vowelTone)}";
                    string validVvH = ValidateAlias(vvH, syllable.vowelTone);
                    string validVvSpace = ValidateAlias(vvSpace, syllable.vowelTone);
                    string validVvNoSpace = ValidateAlias(vvNoSpace, syllable.vowelTone);

                    // VV with space
                    if (HasOto(vvSpace, syllable.vowelTone)) {
                        basePhoneme = vvSpace;
                    } else if (HasOto(validVvSpace, syllable.vowelTone)) {
                        basePhoneme = validVvSpace;
                    }

                    else if (HasOto(vvH, syllable.vowelTone)) {
                        basePhoneme = vvH;
                    } else if (HasOto(validVvH, syllable.vowelTone)) {
                        basePhoneme = validVvH;
                    }
                    // VV without space
                    else if (HasOto(vvNoSpace, syllable.vowelTone)) {
                        basePhoneme = vvNoSpace;
                    } else if (HasOto(validVvNoSpace, syllable.vowelTone)) {
                        basePhoneme = validVvNoSpace;
                    }

                    // Diphthong Fallbacks & Splitting
                    else if (diphthongSplits.ContainsKey(prevV) || diphthongTails.ContainsKey(prevV)) {
                        string cv = "";
                        if (diphthongSplits.ContainsKey(prevV)) {
                            var splitOverride = diphthongSplits[prevV];
                            var vc = AliasFormat(splitOverride[0].Replace("{v}", v), "vcEx", syllable.tone, prevV);
                            cv = AliasFormat(splitOverride[1].Replace("{v}", v), "dynMid", syllable.vowelTone, "");
                            TryAddPhoneme(phonemes, syllable.tone, vc, ValidateAlias(vc, syllable.tone));
                        } else { // Default YAML diphthong logic
                            var tail = diphthongTails[prevV];
                            var vcSpace = AliasFormat($"{prevV} {tail}", "vcEx", syllable.tone, prevV);
                            var vcNoSpace = AliasFormat($"{prevV}{tail}", "vcEx", syllable.tone, prevV);
                            cv = AliasFormat($"{tail} {v}", "dynMid", syllable.vowelTone, "");
                            TryAddPhoneme(phonemes, syllable.tone, vcSpace, ValidateAlias(vcSpace, syllable.tone), vcNoSpace, ValidateAlias(vcNoSpace, syllable.tone));
                        }

                        string validCv = ValidateAlias(cv, syllable.vowelTone);
                        string validV = ValidateAlias(v, syllable.vowelTone);
                        var cvH = ToHiragana(cv, syllable.vowelTone);
                        var validCvH = ValidateAlias(cvH, syllable.vowelTone);


                        if (HasOto(cv, syllable.vowelTone)) {
                            basePhoneme = cv;
                        } else if (HasOto(validCv, syllable.vowelTone)) {
                            basePhoneme = validCv;
                            // hira
                        } else if (HasOto(cvH, syllable.vowelTone)) {
                            basePhoneme = cvH;
                        } else if (HasOto(validCvH, syllable.vowelTone)) {
                            basePhoneme = validCvH;

                        } else if (HasOto(v, syllable.vowelTone)) {
                            basePhoneme = v;
                        } else if (HasOto(validV, syllable.vowelTone)) {
                            basePhoneme = validV;
                        } else {
                            basePhoneme = ValidateAlias(AliasFormat($"- {v}", "dynMid", syllable.vowelTone, ""), syllable.vowelTone);
                            phonemes.Add(ValidateAlias(AliasFormat($"{prevV} -", "dynMid", syllable.tone, ""), syllable.tone));
                        }
                    } else {
                        string validV = ValidateAlias(v, syllable.vowelTone);
                        if (HasOto(v, syllable.vowelTone)) {
                            basePhoneme = v;
                        } else if (HasOto(validV, syllable.vowelTone)) {
                            basePhoneme = validV;
                        } else {
                            basePhoneme = ValidateAlias(AliasFormat($"- {v}", "dynMid", syllable.vowelTone, ""), syllable.vowelTone);
                            phonemes.Add(ValidateAlias(AliasFormat($"{prevV} -", "dynMid", syllable.tone, ""), syllable.tone));
                        }
                    }
                } else {
                    basePhoneme = null;
                }
                // [- CV/C V] or [- C][CV/C V]
            } else if (syllable.IsStartingCVWithOneConsonant) {
                var cv = $"{cc[0]}{v}";
                var crv = $"{cc[0]} {v}";
                var cvH = ToHiragana(cv, syllable.vowelTone);
                var rcv = $"- {cv}";
                var rcvH = $"- {cvH}";
                var rcv1 = $"- {crv}";
                /// - CV
                if (HasOto(rcv, syllable.vowelTone) || HasOto(ValidateAlias(rcv, syllable.vowelTone), syllable.vowelTone) || (HasOto(rcv1, syllable.vowelTone) || HasOto(ValidateAlias(rcv1, syllable.vowelTone), syllable.vowelTone))) {
                    basePhoneme = AliasFormat($"{cc[0]} {v}", "dynStart", syllable.vowelTone, "");
                } else if (HasOto(rcvH, syllable.vowelTone) || HasOto(ValidateAlias(rcvH, syllable.vowelTone), syllable.vowelTone)) {
                    basePhoneme = AliasFormat(cvH, "dynStart", syllable.vowelTone, "");
                    /// CV
                } else if (HasOto(crv, syllable.vowelTone) || HasOto(ValidateAlias(crv, syllable.vowelTone), syllable.vowelTone)) {
                    basePhoneme = AliasFormat($"{cc[0]} {v}", "dynMid", syllable.vowelTone, "");
                    bool foundStart = false;
                    for (int len = cc[0].Length; len > 0; len--) {
                        string c = cc[0].Substring(0, len); // shr -> sh -> s
                        string targetStart = AliasFormat(c, "cc_start", syllable.vowelTone, "");
                        string validStart = ValidateAlias(targetStart, syllable.vowelTone);

                        if (HasOto(targetStart, syllable.vowelTone) || HasOto(validStart, syllable.vowelTone)) {
                            TryAddPhoneme(phonemes, syllable.tone, targetStart, validStart);
                            foundStart = true;
                            break;
                        }
                    }
                    if (!foundStart) {
                        TryAddPhoneme(phonemes, syllable.tone, AliasFormat($"{cc[0]}", "cc_start", syllable.vowelTone, ""), ValidateAlias(AliasFormat($"{cc[0]}", "cc_start", syllable.vowelTone, ""), syllable.vowelTone));
                    }
                } else if (HasOto(cvH, syllable.vowelTone) || HasOto(ValidateAlias(cvH, syllable.vowelTone), syllable.vowelTone)) {
                    basePhoneme = AliasFormat(cvH, "dynMid", syllable.vowelTone, "");
                    bool foundStart = false;
                    for (int len = cc[0].Length; len > 0; len--) {
                        string c = cc[0].Substring(0, len); // shr -> sh -> s
                        string targetStart = AliasFormat(c, "cc_start", syllable.vowelTone, "");
                        string validStart = ValidateAlias(targetStart, syllable.vowelTone);

                        if (HasOto(targetStart, syllable.vowelTone) || HasOto(validStart, syllable.vowelTone)) {
                            TryAddPhoneme(phonemes, syllable.tone, targetStart, validStart);
                            foundStart = true;
                            break;
                        }
                    }
                    if (!foundStart) {
                        TryAddPhoneme(phonemes, syllable.tone, AliasFormat($"{cc[0]}", "cc_start", syllable.vowelTone, ""), ValidateAlias(AliasFormat($"{cc[0]}", "cc_start", syllable.vowelTone, ""), syllable.vowelTone));
                    }
                } else {
                    basePhoneme = AliasFormat($"{cc[0]} {v}", "dynMid", syllable.vowelTone, "");
                    bool foundStart = false;
                    for (int len = cc[0].Length; len > 0; len--) {
                        string c = cc[0].Substring(0, len); // shr -> sh -> s
                        string targetStart = AliasFormat(c, "cc_start", syllable.vowelTone, "");
                        string validStart = ValidateAlias(targetStart, syllable.vowelTone);

                        if (HasOto(targetStart, syllable.vowelTone) || HasOto(validStart, syllable.vowelTone)) {
                            TryAddPhoneme(phonemes, syllable.tone, targetStart, validStart);
                            foundStart = true;
                            break;
                        }
                    }
                    if (!foundStart) {
                        TryAddPhoneme(phonemes, syllable.tone, AliasFormat($"{cc[0]}", "cc_start", syllable.vowelTone, ""), ValidateAlias(AliasFormat($"{cc[0]}", "cc_start", syllable.vowelTone, ""), syllable.vowelTone));
                    }
                }
                // [CCV/CC V] or [C C] + [CV/C V]
            } else if (syllable.IsStartingCVWithMoreThanOneConsonant) {
                // TRY [- CCV]/[- CC V] or [- CC][CCV]/[CC V] or [- C][C C][C V]/[CV]
                var ccv = $"{string.Join("", cc)}{v}";
                var ccv1 = $"{string.Join("", cc)} {v}";
                var cv = $"{cc.Last()}{v}";
                var crv = $"{cc.Last()} {v}";

                var ccvH = ToHiragana($"{string.Join("", cc)}{v}", syllable.vowelTone);
                var ccv1H = ToHiragana($"{string.Join("", cc)} {v}", syllable.vowelTone);
                var cvH = ToHiragana($"{cc.Last()}{v}", syllable.vowelTone);
                var crvH = ToHiragana($"{cc.Last()} {v}", syllable.vowelTone);

                var rccvH = $"- {ccvH}";
                var rccv1H = $"- {ccv1H}";
                var rccv = $"- {ccv}";
                var rccv1 = $"- {ccv1}";


                /// - CCV
                if (HasOto(rccv, syllable.vowelTone) || HasOto(ValidateAlias(rccv, syllable.vowelTone), syllable.vowelTone) || HasOto(rccv1, syllable.vowelTone) || HasOto(ValidateAlias(rccv1, syllable.vowelTone), syllable.vowelTone)) {
                    basePhoneme = AliasFormat($"{string.Join("", cc)} {v}", "dynStart", syllable.vowelTone, "");
                    lastC = 0;
                } else if (HasOto(rccvH, syllable.vowelTone) || HasOto(ValidateAlias(rccvH, syllable.vowelTone), syllable.vowelTone)) {
                    basePhoneme = AliasFormat(rccvH, "dynStart", syllable.vowelTone, "");
                    lastC = 0;
                } else {
                    /// CCV and CV
                    if ((HasOto(ccv, syllable.vowelTone) || HasOto(ValidateAlias(ccv, syllable.vowelTone), syllable.vowelTone) || HasOto(ccv1, syllable.vowelTone) || HasOto(ValidateAlias(ccv1, syllable.vowelTone), syllable.vowelTone))) {
                        basePhoneme = AliasFormat($"{string.Join("", cc)} {v}", "dynMid", syllable.vowelTone, "");
                        lastC = 0;
                    } else if ((HasOto(ccvH, syllable.vowelTone) || HasOto(ValidateAlias(ccvH, syllable.vowelTone), syllable.vowelTone) || HasOto(ccv1H, syllable.vowelTone) || HasOto(ValidateAlias(ccv1H, syllable.vowelTone), syllable.vowelTone))) {
                        basePhoneme = AliasFormat(ccvH, "dynMid", syllable.vowelTone, "");
                        lastC = 0;
                    } else if (HasOto(crv, syllable.vowelTone) || HasOto(ValidateAlias(crv, syllable.vowelTone), syllable.vowelTone) || HasOto(cv, syllable.vowelTone) || HasOto(ValidateAlias(cv, syllable.vowelTone), syllable.vowelTone)) {
                        basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                    } else if (HasOto(cvH, syllable.vowelTone) || HasOto(ValidateAlias(cvH, syllable.vowelTone), syllable.vowelTone) || HasOto(crvH, syllable.vowelTone) || HasOto(ValidateAlias(crvH, syllable.vowelTone), syllable.vowelTone)) {
                        basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                    } else {
                        basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                    }
                    // TRY RCC [- CC]
                    if (!phoneticHint) {
                        for (var i = cc.Length; i > 1; i--) {
                            if (TryAddPhoneme(phonemes, syllable.tone, AliasFormat($"{string.Join("", cc.Take(i))}", "cc_start", syllable.vowelTone, ""), ValidateAlias(AliasFormat($"{string.Join("", cc.Take(i))}", "cc_start", syllable.vowelTone, ""), syllable.vowelTone))) {
                                firstC = i - 1;
                                break;
                            }
                        }
                    }
                    // [- C]
                    if (phonemes.Count == 0) {
                        TryAddPhoneme(phonemes, syllable.tone, AliasFormat($"{cc[0]}", "cc_start", syllable.vowelTone, ""), ValidateAlias(AliasFormat($"{cc[0]}", "cc_start", syllable.vowelTone, ""), syllable.vowelTone));
                    }
                }
            } else { // VCV
                string HprevV = GetVcVowel(prevV);
                var crv = $"{cc.Last()} {v}";
                var cv = $"{cc.Last()}{v}";
                var cvH = ToHiragana(cv, syllable.vowelTone);
                var vcv = $"{prevV} {cc[0]}{v}";
                var vcvH = $"{prevV} {cvH}";
                var vcvH2 = $"{HprevV} {vH}{cc[0]}";
                var vcv2 = $"{prevV}{cc[0]}{v}";
                var vcvEnd = $"{prevV}{cc[0]} {v}";
                var vccv = $"{prevV} {string.Join("", cc)}{v}";
                var vccvH = $"{prevV} {ToHiragana($"{string.Join("", cc)}{v}", syllable.vowelTone)}";
                var vccv2 = $"{prevV} {string.Join("", cc)}";
                var vccv3 = $"{prevV}{string.Join("", cc)}";
                bool sameSubbank = AreTonesFromTheSameSubbank(syllable.tone, syllable.vowelTone);

                // Use regular VCV if the current word starts with one consonant and the previous word ends with none
                if (sameSubbank && syllable.IsVCVWithOneConsonant && (HasOto(vcv, syllable.vowelTone) && HasOto(ValidateAlias(vcv), syllable.vowelTone)) && prevWordConsonantsCount == 0 && CurrentWordCc.Length == 1) {
                    basePhoneme = vcv;
                } else if (sameSubbank && syllable.IsVCVWithOneConsonant && (HasOto(vcvH, syllable.vowelTone) && HasOto(ValidateAlias(vcvH), syllable.vowelTone)) && prevWordConsonantsCount == 0 && CurrentWordCc.Length == 1) {
                    basePhoneme = vcvH;
                } else if (sameSubbank && syllable.IsVCVWithOneConsonant && (HasOto(vcvH2, syllable.vowelTone) && HasOto(ValidateAlias(vcvH2), syllable.vowelTone)) && prevWordConsonantsCount == 0 && CurrentWordCc.Length == 1) {
                    basePhoneme = vcvH2;
                } else if (sameSubbank && syllable.IsVCVWithOneConsonant && (HasOto(vcv2, syllable.vowelTone) && HasOto(ValidateAlias(vcv2), syllable.vowelTone)) && prevWordConsonantsCount == 0 && CurrentWordCc.Length == 1) {
                    basePhoneme = vcv2;
                    // Use end VCV if current word does not start with a consonant but the previous word does end with one
                } else if (sameSubbank && syllable.IsVCVWithOneConsonant && prevWordConsonantsCount == 1 && CurrentWordCc.Length == 0 && (HasOto(vcvEnd, syllable.vowelTone) && HasOto(ValidateAlias(vcvEnd), syllable.vowelTone))) {
                    basePhoneme = vcvEnd;
                    // Use regular VCV if end VCV does not exist
                } else if (sameSubbank && syllable.IsVCVWithOneConsonant && (!HasOto(vcvEnd, syllable.vowelTone) && !HasOto(ValidateAlias(vcvEnd), syllable.vowelTone)) && (HasOto(vcv, syllable.vowelTone) && HasOto(ValidateAlias(vcv), syllable.vowelTone))) {
                    basePhoneme = vcv;
                    // VCV with multiple consonants, only for current word onset and null previous word ending
                } else if (sameSubbank && syllable.IsVCVWithMoreThanOneConsonant && (HasOto(vccv, syllable.vowelTone) && HasOto(ValidateAlias(vccv), syllable.vowelTone)) && prevWordConsonantsCount == 0) {
                    basePhoneme = vccv;
                    lastC = 0;
                } else if (sameSubbank && syllable.IsVCVWithMoreThanOneConsonant && (HasOto(vccvH, syllable.vowelTone) && HasOto(ValidateAlias(vccvH), syllable.vowelTone)) && prevWordConsonantsCount == 0) {
                    basePhoneme = vccvH;
                    lastC = 0;
                } else if (sameSubbank && syllable.IsVCVWithMoreThanOneConsonant && (HasOto(vccv3, syllable.vowelTone) && HasOto(ValidateAlias(vccv3), syllable.vowelTone))) {
                    basePhoneme = AliasFormat($"{prevV} {string.Join("", cc)}{v}", "dynMid", syllable.vowelTone, "");
                    lastC = 0;
                } else {
                    /// CV
                    if (HasOto(cvH, syllable.vowelTone) || HasOto(ValidateAlias(cvH, syllable.vowelTone), syllable.vowelTone)) {
                        basePhoneme = AliasFormat(cvH, "dynMid", syllable.vowelTone, "");
                    } else if (HasOto(crv, syllable.vowelTone) || HasOto(ValidateAlias(crv, syllable.vowelTone), syllable.vowelTone) || HasOto(cv, syllable.vowelTone) || HasOto(ValidateAlias(cv, syllable.vowelTone), syllable.vowelTone)) {
                        basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                    } else {
                        basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                    }
                    // try [CC V] or [CCV]
                    for (var i = firstC; i < cc.Length - 1; i++) {
                        var ccv1 = $"{string.Join("", cc)} {v}";
                        var ccv = $"{string.Join("", cc)}{v}";
                        var ccvH = ToHiragana($"{string.Join("", cc)}{v}", syllable.vowelTone);
                        /// CCV
                        if (CurrentWordCc.Length >= 2) {
                            if ((HasOto(ccvH, syllable.vowelTone) || HasOto(ValidateAlias(ccvH), syllable.vowelTone))) {
                                basePhoneme = AliasFormat(ccvH, "dynMid", syllable.vowelTone, "");
                                lastC = i;
                                break;
                            } else if ((HasOto(ccv, syllable.vowelTone) || HasOto(ValidateAlias(ccv), syllable.vowelTone) || HasOto(ccv1, syllable.vowelTone) || HasOto(ValidateAlias(ccv1), syllable.vowelTone))) {
                                basePhoneme = AliasFormat($"{string.Join("", cc)} {v}", "dynMid", syllable.vowelTone, "");
                                lastC = i;
                                break;
                            } else if (HasOto(cvH, syllable.vowelTone) || HasOto(ValidateAlias(cvH, syllable.vowelTone), syllable.vowelTone)) {
                                basePhoneme = AliasFormat(cvH, "dynMid", syllable.vowelTone, "");
                            } else if (HasOto(crv, syllable.vowelTone) || HasOto(ValidateAlias(crv, syllable.vowelTone), syllable.vowelTone) || HasOto(cv, syllable.vowelTone) || HasOto(ValidateAlias(cv, syllable.vowelTone), syllable.vowelTone)) {
                                basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                            } else {
                                basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                            }
                            /// C-Last
                        } else if (CurrentWordCc.Length == 1 && PreviousWordCc.Length == 1) {
                            if (HasOto(cvH, syllable.vowelTone) || HasOto(ValidateAlias(cvH), syllable.vowelTone)) {
                                basePhoneme = AliasFormat(cvH, "dynMid", syllable.vowelTone, "");
                            } else if (HasOto(crv, syllable.vowelTone) || HasOto(ValidateAlias(crv), syllable.vowelTone) || HasOto(cv, syllable.vowelTone) || HasOto(ValidateAlias(cv), syllable.vowelTone)) {
                                basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                            } else {
                                basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                            }
                        }
                    }

                    string vcPrevV = GetVcVowel(prevV);

                    // try [V C], [V CC], [VC C], [V -][- C]
                    for (var i = lastC + 1; i >= 0; i--) {
                        string c1 = cc[0];
                        string c12 = string.Join("", cc.Take(2));

                        var vcc = ResolveVcAlias($"{prevV} {c12}", $"{vcPrevV} {c12}", syllable.tone);
                        var vccR = ResolveVcAlias($"{prevV}{c12} -", $"{vcPrevV}{c12} -", syllable.tone);
                        var vccR2 = ResolveVcAlias($"{prevV} {c12} -", $"{vcPrevV} {c12} -", syllable.tone);
                        var vc = ResolveVcAlias($"{prevV} {c1}", $"{vcPrevV} {c1}", syllable.tone);
                        var vcR = ResolveVcAlias($"{prevV}{c1} -", $"{vcPrevV}{c1} -", syllable.tone);
                        var vr = AliasFormat($"{v} -", "ending", syllable.tone, "");

                        // Boolean Triggers
                        bool CCV = false;
                        if (CurrentWordCc.Length >= 2) {
                            if (HasOto(AliasFormat($"{string.Join("", cc)} {v}", "dynMid", syllable.vowelTone, ""), syllable.vowelTone)) {
                                CCV = true;
                            }
                        }

                        bool hasVC = HasOto(vc, syllable.tone) || HasOto(ValidateAlias(vc, syllable.tone), syllable.tone);

                        // Check if cc forms a true CCV onset (e.g., "flap" -> fl, "splash" -> spl, "sky" -> sk)
                        // vs. coda + single onset inside the same note (e.g., [ih p g ax] -> "p" coda + "g" onset)
                        bool isCcvOnset = false;
                        if (cc.Length >= 2) {
                            string c2 = cc[1];
                            string pair = $"{c1} {c2}";
                            string joined2 = $"{c1}{c2}";
                            string joinedAll = string.Join("", cc);
                            string ccvAll = $"{joinedAll}{v}";
                            string ccvSpaceAll = $"{joinedAll} {v}";
                            string ccvAllH = ToHiragana(ccvAll, syllable.vowelTone);

                            // 1. Bank has CCV, [C1 C2], or joined cluster [CC] / [CCC]
                            if (HasOto(pair, syllable.tone) || HasOto(ValidateAlias(pair, syllable.tone), syllable.tone) ||
                                HasOto(joined2, syllable.tone) || HasOto(ValidateAlias(joined2, syllable.tone), syllable.tone) ||
                                HasOto(joinedAll, syllable.tone) || HasOto(ValidateAlias(joinedAll, syllable.tone), syllable.tone) ||
                                HasOto(ccvAll, syllable.vowelTone) || HasOto(ValidateAlias(ccvAll, syllable.vowelTone), syllable.vowelTone) ||
                                HasOto(ccvSpaceAll, syllable.vowelTone) || HasOto(ValidateAlias(ccvSpaceAll, syllable.vowelTone), syllable.vowelTone) ||
                                HasOto(ccvAllH, syllable.vowelTone) || HasOto(ValidateAlias(ccvAllH, syllable.vowelTone), syllable.vowelTone)) {
                                isCcvOnset = true;
                            } else {
                                for (int len = c2.Length; len > 0; len--) {
                                    string ccTry = $"{c1} {c2.Substring(0, len)}";
                                    if (HasOto(ccTry, syllable.tone) || HasOto(ValidateAlias(ccTry, syllable.tone), syllable.tone)) {
                                        isCcvOnset = true;
                                        break;
                                    }
                                }
                            }

                            // 2. Phonotactic CCV onset check (liquid/semivowel glide like fl/br/tr, or s/sh + stop/nasal/fricative like sp/st/sk)
                            if (!isCcvOnset) {
                                string vC2 = ValidateAlias(c2, syllable.tone);
                                string vLast = ValidateAlias(cc.Last(), syllable.tone);
                                if (liquid.Contains(c2) || semivowel.Contains(c2) ||
                                    liquid.Contains(vC2) || semivowel.Contains(vC2) ||
                                    (cc.Length >= 3 && (liquid.Contains(cc.Last()) || semivowel.Contains(cc.Last()) ||
                                                        liquid.Contains(vLast) || semivowel.Contains(vLast)))) {
                                    isCcvOnset = true;
                                } else if ((c1 == "s" || c1 == "sh") &&
                                           (c2 == "p" || c2 == "t" || c2 == "k" || c2 == "m" || c2 == "n" || c2 == "f" || c2 == "v" || c2 == "th")) {
                                    isCcvOnset = true;
                                }
                            }
                        }

                        // Use [V C1 -] when:
                        // 1. Previous word ends with 1 coda consonant and current word starts with >= 1 consonant, OR
                        // 2. Inside the same note (PreviousWordCc.Length == 0), cc is NOT a CCV onset (coda C1 + 1 onset C2, e.g., [ihp -][gax])
                        bool useVcR = (HasOto(vcR, syllable.tone) || HasOto(ValidateAlias(vcR, syllable.tone), syllable.tone)) &&
                                      ((syllable.PreviousWordCc.Length == 1 && syllable.CurrentWordCc.Length >= 1) ||
                                       (syllable.PreviousWordCc.Length == 0 && cc.Length >= 2 && !isCcvOnset));

                        bool useVccR = syllable.PreviousWordCc.Length == 2 &&
                                       (HasOto(vccR, syllable.tone) || HasOto(ValidateAlias(vccR, syllable.tone), syllable.tone) ||
                                        HasOto(vccR2, syllable.tone) || HasOto(ValidateAlias(vccR2, syllable.tone), syllable.tone));

                        if ((HasOto(vcc, syllable.tone) || HasOto(ValidateAlias(vcc, syllable.tone), syllable.tone)) && CCV) {
                            TryAddPhoneme(phonemes, syllable.tone, vcc, ValidateAlias(vcc, syllable.tone));
                            firstC = 1;
                            break;
                        } else if (useVccR) {
                            if (HasOto(vccR, syllable.tone) || HasOto(ValidateAlias(vccR, syllable.tone), syllable.tone)) {
                                TryAddPhoneme(phonemes, syllable.tone, vccR, ValidateAlias(vccR, syllable.tone));
                            } else {
                                TryAddPhoneme(phonemes, syllable.tone, vccR2, ValidateAlias(vccR2, syllable.tone));
                            }
                            firstC = 2;
                            break;
                        } else if (useVcR) {
                            TryAddPhoneme(phonemes, syllable.tone, vcR, ValidateAlias(vcR, syllable.tone));
                            firstC = 1;
                            break;
                        }

                        bool lastVC = false;
                        if (!hasVC) {
                            for (int len = cc[0].Length; len > 0; len--) {
                                string c = cc[0].Substring(0, len);   // shr → sh → s
                                string vcTry = ResolveVcAlias($"{prevV} {c}", $"{vcPrevV} {c}", syllable.tone);

                                if (HasOto(vcTry, syllable.tone) || HasOto(ValidateAlias(vcTry, syllable.tone), syllable.tone)) {
                                    TryAddPhoneme(phonemes, syllable.tone, vcTry, ValidateAlias(vcTry, syllable.tone));
                                    lastVC = true;
                                    break;
                                }
                            }
                        }
                        if (lastVC) {
                            break;
                        }

                        if (hasVC) {
                            TryAddPhoneme(phonemes, syllable.tone, vc, ValidateAlias(vc, syllable.tone));
                            break;
                        } else {
                            continue;
                        }
                    }
                }
            }
            string FindCcEndAlias(string cluster, int tone, int vowelTone) {
                string[] candidates = {
                    AliasFormat(cluster, "cc_endB", vowelTone, ""),
                    ValidateAlias(AliasFormat(cluster, "cc_endB", vowelTone, ""), vowelTone),
                    AliasFormat(cluster, "cc_endB", tone, ""),
                    ValidateAlias(AliasFormat(cluster, "cc_endB", tone, ""), tone),
                    $"{cluster} -",
                    ValidateAlias($"{cluster} -", tone),
                    $"{cluster}-",
                    ValidateAlias($"{cluster}-", tone)
                };
                return candidates.FirstOrDefault(c => !string.IsNullOrEmpty(c) && HasOto(c, tone));
            }

            string FindCcInAlias(string cluster, int tone, int vowelTone) {
                string[] candidates = {
                    AliasFormat(cluster, "cc_inB", vowelTone, ""),
                    ValidateAlias(AliasFormat(cluster, "cc_inB", vowelTone, ""), vowelTone),
                    AliasFormat(cluster, "cc_inB", tone, ""),
                    ValidateAlias(AliasFormat(cluster, "cc_inB", tone, ""), tone),
                    $"- {cluster}",
                    ValidateAlias($"- {cluster}", tone),
                    $"-{cluster}",
                    ValidateAlias($"-{cluster}", tone)
                };
                return candidates.FirstOrDefault(c => !string.IsNullOrEmpty(c) && HasOto(c, tone));
            }

            int prevCcLen = PreviousWordCc?.Length ?? 0;
            bool afterCcEnd = false;

            for (var i = firstC; i < lastC; i++) {
                bool hasVowel = !string.IsNullOrEmpty(v);
                bool inCoda = !hasVowel || i < prevCcLen;

                var cluster = string.Join("", cc.Skip(i));           // e.g., "br", "spl", "str"
                var remCluster = string.Join("", cc.Skip(i + 1));    // e.g., "r", "pl", "tr"
                var ccv = $"{remCluster} {v}";
                var ccv1 = $"{remCluster}{v}";
                var ccvH = ToHiragana(ccv1, syllable.tone);
                var cc1 = $"{string.Join(" ", cc.Skip(i))}";
                var lcv = $"{cc.Last()} {v}";
                var cv = $"{cc.Last()}{v}";
                var cvH = ToHiragana(cv, syllable.vowelTone);

                bool hasBaseCv = hasVowel && (
                    HasOto(cv, syllable.vowelTone) || HasOto(ValidateAlias(cv, syllable.vowelTone), syllable.vowelTone) ||
                    HasOto(lcv, syllable.vowelTone) || HasOto(ValidateAlias(lcv, syllable.vowelTone), syllable.vowelTone));
                bool hasBaseCvH = hasVowel && !hasBaseCv && (
                    HasOto(cvH, syllable.vowelTone) || HasOto(ValidateAlias(cvH, syllable.vowelTone), syllable.vowelTone));

                bool usedFullCluster = false;

                // If previous step used [cc -] or [ccc -], the next cc uses [- ccc] / [- cc] / [- c]
                if (afterCcEnd) {
                    afterCcEnd = false;
                    int remCount = cc.Length - i;
                    string matchedIn = null;
                    int matchedLen = 0;

                    for (int len = Math.Min(3, remCount); len >= 1; len--) {
                        string subCluster = string.Join("", cc.Skip(i).Take(len));
                        matchedIn = FindCcInAlias(subCluster, syllable.tone, syllable.vowelTone);
                        if (!string.IsNullOrEmpty(matchedIn)) {
                            matchedLen = len;
                            break;
                        }
                    }

                    if (!string.IsNullOrEmpty(matchedIn)) {
                        if (i + matchedLen - 1 >= lastC) {
                            // Reaches cc.Last() right before the vowel (e.g., [- spl][l ae] or [- sp][p ae])
                            cc1 = matchedIn;
                            if (hasVowel) {
                                if (hasBaseCv) {
                                    basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                                } else if (hasBaseCvH) {
                                    basePhoneme = AliasFormat(cvH, "dynMid", syllable.vowelTone, "");
                                }
                            }
                            lastC = i;
                            usedFullCluster = true;
                        } else {
                            // More consonants follow after this [- ccc] / [- cc] / [- c]
                            TryAddPhoneme(phonemes, syllable.tone, matchedIn, ValidateAlias(matchedIn, syllable.tone));
                            i += matchedLen - 1;
                            continue;
                        }
                    }
                }

                //  Onset CC / CCC + CV (e.g., [br][r a], [spl][l i]) — only when not in previous word's coda
                if (!usedFullCluster && !inCoda && hasVowel && (hasBaseCv || hasBaseCvH)) {
                    string[] clusterCandidates = i == firstC
                        ? new[] {
                        cluster,
                        ValidateAlias(cluster, syllable.tone),
                        AliasFormat(cluster, "cc_inB", syllable.tone, ""),
                        ValidateAlias(AliasFormat(cluster, "cc_inB", syllable.tone, ""), syllable.tone)
                                }
                                : new[] {
                        cluster,
                        ValidateAlias(cluster, syllable.tone)
                                };

                    var matchedCluster = clusterCandidates.FirstOrDefault(c => !string.IsNullOrEmpty(c) && HasOto(c, syllable.tone));
                    if (!string.IsNullOrEmpty(matchedCluster)) {
                        cc1 = matchedCluster;
                        basePhoneme = hasBaseCv
                            ? AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "")
                            : AliasFormat(cvH, "dynMid", syllable.vowelTone, "");
                        lastC = i;
                        usedFullCluster = true;
                    }
                }

                //  Standard [C1 C2] and prefix reduction (e.g., shr -> sh -> s)
                if (!usedFullCluster) {
                    for (int len = cc[i + 1].Length; len > 0; len--) {
                        string c = cc[i + 1].Substring(0, len);   // shr → sh → s
                        string ccTry = $"{cc[i]} {c}";

                        if (HasOto(ccTry, syllable.tone) && !(HasOto(cc1, syllable.tone) || HasOto(ValidateAlias(cc1, syllable.tone), syllable.tone))) {
                            cc1 = ccTry;
                            break;
                        }
                    }

                    if (!HasOto(cc1, syllable.tone)) {
                        cc1 = ValidateAlias(cc1, syllable.tone);
                    }
                    // [C1 C2]
                    if (!HasOto(cc1, syllable.tone)) {
                        cc1 = $"{cc[i]} {cc[i + 1]}";
                    }
                    if (!HasOto(cc1, syllable.tone)) {
                        cc1 = ValidateAlias(cc1, syllable.tone);
                    }

                    // CC / CCC FALLBACKS (when [C1 C2] is not in oto)
                    if (!HasOto(cc1, syllable.tone)) {
                        if (inCoda) {
                            // Coda boundary: do not consume consonants belonging to CurrentWordCc
                            int codaEnd = hasVowel ? Math.Min(cc.Length, prevCcLen) : cc.Length;
                            int codaAvail = codaEnd - i;

                            // Try [ccc -] first (e.g., [kts -]), then [cc -] (e.g., [ts -], [sht -])
                            if (codaAvail >= 3) {
                                string cccCoda = $"{cc[i]}{cc[i + 1]}{cc[i + 2]}";
                                var matchedCccEnd = FindCcEndAlias(cccCoda, syllable.tone, syllable.vowelTone);
                                if (!string.IsNullOrEmpty(matchedCccEnd)) {
                                    TryAddPhoneme(phonemes, syllable.tone, matchedCccEnd, ValidateAlias(matchedCccEnd, syllable.tone));
                                    afterCcEnd = true;
                                    i += 2; // Consumes cc[i], cc[i+1], cc[i+2]
                                    continue;
                                }
                            }
                            if (codaAvail >= 2) {
                                string ccCoda = $"{cc[i]}{cc[i + 1]}";
                                var matchedCcEnd = FindCcEndAlias(ccCoda, syllable.tone, syllable.vowelTone);
                                if (!string.IsNullOrEmpty(matchedCcEnd)) {
                                    TryAddPhoneme(phonemes, syllable.tone, matchedCcEnd, ValidateAlias(matchedCcEnd, syllable.tone));
                                    afterCcEnd = true;
                                    i += 1; // Consumes cc[i], cc[i+1]
                                    continue;
                                }
                            }
                        } else if (hasVowel && (hasBaseCv || hasBaseCvH)) {
                            // Onset [cc -] / [ccc -] fallback (e.g., [spl -][l i], [sp -][- l][l i])
                            int remCount = cc.Length - i;
                            for (int len = Math.Min(3, remCount); len >= 2; len--) {
                                string subCluster = string.Join("", cc.Skip(i).Take(len));
                                var matchedOnsetEnd = FindCcEndAlias(subCluster, syllable.tone, syllable.vowelTone);
                                if (!string.IsNullOrEmpty(matchedOnsetEnd)) {
                                    if (i + len - 1 >= lastC) {
                                        cc1 = matchedOnsetEnd;
                                        basePhoneme = hasBaseCv
                                            ? AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "")
                                            : AliasFormat(cvH, "dynMid", syllable.vowelTone, "");
                                        lastC = i;
                                        usedFullCluster = true;
                                    } else {
                                        TryAddPhoneme(phonemes, syllable.tone, matchedOnsetEnd, ValidateAlias(matchedOnsetEnd, syllable.tone));
                                        afterCcEnd = true;
                                        i += len - 1;
                                    }
                                    break;
                                }
                            }
                            if (afterCcEnd) {
                                continue;
                            }
                        }
                    }

                    if (!HasOto(cc1, syllable.tone)) {
                        cc1 = ValidateAlias(cc1, syllable.tone);
                    }
                }

                if (CurrentWordCc.Length >= 2) {
                    bool canGlide = true;
                    if (!usedFullCluster) {
                        if (HasOto(ccv, syllable.vowelTone) || HasOto(ValidateAlias(ccv, syllable.vowelTone), syllable.vowelTone) ||
                            HasOto(ccv1, syllable.vowelTone) || HasOto(ValidateAlias(ccv1, syllable.vowelTone), syllable.vowelTone)) {
                            basePhoneme = AliasFormat($"{remCluster} {v}", "dynMid", syllable.vowelTone, "");
                            lastC = i;
                        } else if (HasOto(ccvH, syllable.vowelTone) || HasOto(ValidateAlias(ccvH, syllable.vowelTone), syllable.vowelTone)) {
                            basePhoneme = AliasFormat(ccvH, "dynMid", syllable.vowelTone, "");
                            lastC = i;
                        } else if (hasBaseCvH && HasOto(cc1, syllable.tone) && !HasOto(ccv, syllable.vowelTone)) {
                            basePhoneme = AliasFormat(cvH, "dynMid", syllable.vowelTone, "");
                        } else if (hasBaseCv && HasOto(cc1, syllable.tone) && !HasOto(ccv, syllable.vowelTone)) {
                            basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                        }

                        // [C1 C2C3]
                        if (HasOto($"{cc[i]} {remCluster}", syllable.tone)) {
                            cc1 = $"{cc[i]} {remCluster}";
                            lastC = i;
                        }
                    }

                    if (canGlide) {
                        var glideTarget = usedFullCluster ? cc.Last() : cc[i + 1];
                        if (liquid.Contains(glideTarget) || semivowel.Contains(glideTarget) ||
                            liquid.Contains(ValidateAlias(glideTarget)) || semivowel.Contains(ValidateAlias(glideTarget))) {
                            glides(cc1);
                        }
                    }
                } else if (CurrentWordCc.Length == 1 && PreviousWordCc.Length == 1) {
                    if (!usedFullCluster) {
                        if (hasBaseCvH && HasOto(cc1, syllable.tone) && !HasOto(ccv, syllable.vowelTone)) {
                            basePhoneme = AliasFormat(cvH, "dynMid", syllable.vowelTone, "");
                        } else if (hasBaseCv && HasOto(cc1, syllable.tone) && !HasOto(ccv, syllable.vowelTone)) {
                            basePhoneme = AliasFormat($"{cc.Last()} {v}", "dynMid", syllable.vowelTone, "");
                        }
                    }
                    if (!HasOto(cc1, syllable.tone)) {
                        cc1 = $"{cc[i]} {cc[i + 1]}";
                    }
                }

                if (i + 1 < lastC) {
                    if (HasOto(cc1, syllable.tone) && !cc1.Contains(cluster)) {
                        // like [V C1] [C1 C2] [C2 C3] [C3 ..]
                        phonemes.Add(cc1);
                    } else if (TryAddPhoneme(phonemes, syllable.tone, cc1, ValidateAlias(cc1, syllable.tone))) {
                        // like [V C1] [C1 C2] [C2 ..]
                        if (cc1.Contains($"{string.Join(" ", cc.Skip(i + 1))}")) {
                            i++;
                        }
                    } else {
                        // singular cc
                        if (PreviousWordCc.Contains(cc1) == CurrentWordCc.Contains(cc1)) {
                            cc1 = ValidateAlias(cc1, syllable.tone);
                        } else {
                            TryAddPhoneme(phonemes, syllable.tone, cc1, cc[i], ValidateAlias(cc[i], syllable.tone));
                        }
                    }
                } else {
                    TryAddPhoneme(phonemes, syllable.tone, cc1, ValidateAlias(cc1, syllable.tone));
                }
            }

            // If [cc -] / [ccc -] ended right before a single remaining onset consonant (i == lastC)
            if (afterCcEnd && lastC < cc.Length && !string.IsNullOrEmpty(v)) {
                var matchedInSingle = FindCcInAlias(cc[lastC], syllable.tone, syllable.vowelTone);
                if (!string.IsNullOrEmpty(matchedInSingle)) {
                    TryAddPhoneme(phonemes, syllable.tone, matchedInSingle, ValidateAlias(matchedInSingle, syllable.tone));
                }
            }

            phonemes.Add(basePhoneme);
            return phonemes;
        }

        protected override List<string> ProcessEnding(Ending ending) {
            string prevV = ReplacePhoneme(ending.prevV, ending.tone);
            string[] cc = ending.cc.Select(c => ReplacePhoneme(c, ending.tone)).ToArray();
            string v = ReplacePhoneme(ending.prevV, ending.tone);
            var phonemes = new List<string>();
            var lastC = cc.Length - 1;
            var firstC = 0;
            string t = ending.HasTail ? ReplacePhoneme(ending.tail, ending.tone) : "-";


            if (ending.IsEndingV) {
                var vR = $"{prevV} {t}";
                var vR1 = $"{prevV} R";
                var vR2 = $"{prevV}{t}";
                if (HasOto(vR1, ending.tone) || HasOto(ValidateAlias(vR1, ending.tone), ending.tone)) {
                    TryAddPhoneme(phonemes, ending.tone, vR1, ValidateAlias(vR1, ending.tone));
                } else if (HasOto(vR, ending.tone) || HasOto(ValidateAlias(vR, ending.tone), ending.tone) || HasOto(vR2, ending.tone) || HasOto(ValidateAlias(vR2, ending.tone), ending.tone)) {
                    TryAddPhoneme(phonemes, ending.tone, AliasFormat($"{prevV}", "ending", ending.tone, "", t), ValidateAlias(AliasFormat($"{prevV}", "ending", ending.tone, "", t), ending.tone));
                }
            } else if (ending.IsEndingVCWithOneConsonant) {
                var vc = $"{prevV} {cc[0]}";
                var vcr = $"{prevV} {cc[0]}{t}";
                var vcr2 = $"{prevV}{cc[0]} {t}";
                var vcr3 = $"{prevV} {cc[0]} {t}";
                var vcr4 = $"{prevV}{cc[0]}{t}";
                if (!RomajiException.Contains(cc[0])) {
                    if (HasOto(vcr, ending.tone) || HasOto(ValidateAlias(vcr, ending.tone), ending.tone) || (HasOto(vcr2, ending.tone) || HasOto(ValidateAlias(vcr2, ending.tone), ending.tone))) {
                        TryAddPhoneme(phonemes, ending.tone, AliasFormat($"{v} {cc[0]}", "dynEnd", ending.tone, "", t), ValidateAlias(AliasFormat($"{v} {cc[0]}", "dynEnd", ending.tone, "", t), ending.tone));
                    } else if (HasOto(vcr3, ending.tone) || HasOto(ValidateAlias(vcr3, ending.tone), ending.tone)) {
                        TryAddPhoneme(phonemes, ending.tone, vcr3, ValidateAlias(vcr3, ending.tone));
                    } else if (HasOto(vcr4, ending.tone) || HasOto(ValidateAlias(vcr4, ending.tone), ending.tone)) {
                        TryAddPhoneme(phonemes, ending.tone, vcr4, ValidateAlias(vcr4, ending.tone));
                    } else if (HasOto(vc, ending.tone) || HasOto(ValidateAlias(vc, ending.tone), ending.tone)) {
                        TryAddPhoneme(phonemes, ending.tone, vc, ValidateAlias(vc, ending.tone));
                        if (vc.Contains(cc[0])) {
                            TryAddPhoneme(phonemes, ending.tone, AliasFormat($"{cc[0]}", "ending", ending.tone, "", t), ValidateAlias(AliasFormat($"{cc[0]}", "ending", ending.tone, "", t), ending.tone));
                        }
                    } else {
                        for (int len = cc[0].Length; len > 0; len--) {
                            string c = cc[0].Substring(0, len);   // shr → sh → s
                            string vcTry = $"{prevV} {c}";
                            if (HasOto(vcTry, ending.tone) || HasOto(ValidateAlias(vcTry, ending.tone), ending.tone)) {
                                TryAddPhoneme(phonemes, ending.tone, vcTry, ValidateAlias(vcTry, ending.tone));
                                break;
                            }
                        }
                        if (vc.Contains(cc[0])) {
                            TryAddPhoneme(phonemes, ending.tone, AliasFormat($"{cc[0]}", "ending", ending.tone, "", t), ValidateAlias(AliasFormat($"{cc[0]}", "ending", ending.tone, "", t), ending.tone));
                        }
                    }
                }
            } else {
                for (var i = lastC; i >= 0; i--) {
                    var vr = $"{v} {t}";
                    var vr1 = $"{v} R";
                    var vr2 = $"{v}{t}";
                    var vcc = $"{v} {string.Join("", cc.Take(2))}{t}";
                    var vcc2 = $"{v}{string.Join(" ", cc.Take(2))} {t}";
                    var vcc3 = $"{v}{string.Join(" ", cc.Take(2))}";
                    var vcc4 = $"{v} {string.Join("", cc.Take(2))}";
                    var vc = $"{v} {cc[0]}";
                    if (!RomajiException.Contains(cc[0])) {
                        if (i == 0) {
                            if (HasOto(vr, ending.tone) || HasOto(ValidateAlias(vr, ending.tone), ending.tone) || HasOto(vr2, ending.tone) || HasOto(ValidateAlias(vr2, ending.tone), ending.tone) || HasOto(vr1, ending.tone) || HasOto(ValidateAlias(vr1, ending.tone), ending.tone) && !HasOto(vc, ending.tone)) {
                                TryAddPhoneme(phonemes, ending.tone, AliasFormat($"{v}", "ending", ending.tone, "", t), ValidateAlias(AliasFormat($"{v}", "ending", ending.tone, "", t), ending.tone));
                            }
                            break;
                        } else if (HasOto(vcc, ending.tone) || HasOto(ValidateAlias(vcc, ending.tone), ending.tone) && lastC == 1) {
                            TryAddPhoneme(phonemes, ending.tone, vcc, ValidateAlias(vcc, ending.tone));
                            firstC = 1;
                            break;
                        } else if (HasOto(vcc2, ending.tone) || HasOto(ValidateAlias(vcc2, ending.tone), ending.tone) && lastC == 1) {
                            TryAddPhoneme(phonemes, ending.tone, vcc2, ValidateAlias(vcc2, ending.tone));
                            firstC = 1;
                            break;
                        } else if ((HasOto(vcc3, ending.tone) || HasOto(ValidateAlias(vcc3, ending.tone), ending.tone))) {
                            TryAddPhoneme(phonemes, ending.tone, vcc3, ValidateAlias(vcc3, ending.tone));
                            if (vcc3.EndsWith(cc.Last()) && lastC == 1) {
                                if (consonants.Contains(cc.Last())) {
                                    TryAddPhoneme(phonemes, ending.tone, AliasFormat($"{cc.Last()}", "ending", ending.tone, "", t), ValidateAlias(AliasFormat($"{cc.Last()}", "ending", ending.tone, "", t), ending.tone));
                                }
                            }
                            firstC = 1;
                            break;
                        } else if ((HasOto(vcc4, ending.tone) || HasOto(ValidateAlias(vcc4, ending.tone), ending.tone))) {
                            TryAddPhoneme(phonemes, ending.tone, vcc4, ValidateAlias(vcc4, ending.tone));
                            if (vcc4.EndsWith(cc.Last()) && lastC == 1) {
                                if (consonants.Contains(cc.Last())) {
                                    TryAddPhoneme(phonemes, ending.tone, AliasFormat($"{cc.Last()}", "ending", ending.tone, "", t), ValidateAlias(AliasFormat($"{cc.Last()}", "ending", ending.tone, "", t), ending.tone));
                                }
                            }
                            firstC = 1;
                            break;
                        } else if (!!HasOto(vcc, ending.tone) && !HasOto(ValidateAlias(vcc, ending.tone), ending.tone)
                                || !HasOto(vcc2, ending.tone) && HasOto(ValidateAlias(vcc2, ending.tone), ending.tone)
                                || !HasOto(vcc3, ending.tone) && HasOto(ValidateAlias(vcc3, ending.tone), ending.tone)
                                || !HasOto(vcc4, ending.tone) && HasOto(ValidateAlias(vcc4, ending.tone), ending.tone)) {
                            TryAddPhoneme(phonemes, ending.tone, vc, ValidateAlias(vc, ending.tone));
                            break;
                        } else {
                            for (int len = cc[0].Length; len > 0; len--) {
                                string c = cc[0].Substring(0, len);   // shr → sh → s
                                string vcTry = $"{prevV} {c}";
                                if (HasOto(vcTry, ending.tone) || HasOto(ValidateAlias(vcTry, ending.tone), ending.tone)) {
                                    TryAddPhoneme(phonemes, ending.tone, vcTry, ValidateAlias(vcTry, ending.tone));
                                    break;
                                }
                            }
                            break;
                        }
                    }
                }
                for (var i = firstC; i < lastC; i++) {
                    int remainingCount = cc.Length - i;
                    bool matchedEndingCluster = false;

                    // ([ccc-], [c cc-], [cc c-], [cc-], [c c-])
                    if (remainingCount >= 2) {
                        for (int clusterLength = Math.Min(3, remainingCount); clusterLength >= 2; clusterLength--) {
                            if (i + clusterLength == cc.Length) {
                                var cluster = cc.Skip(i).Take(clusterLength).ToArray();
                                var patterns = new List<string> {
                                    string.Join("", cluster) // "st", "str"
                                };

                                if (clusterLength == 3) {
                                    patterns.Add($"{cluster[0]} {cluster[1]}{cluster[2]}"); // "s tr"
                                    patterns.Add($"{cluster[0]}{cluster[1]} {cluster[2]}"); // "st r"
                                    patterns.Add($"{cluster[0]} {cluster[1]} {cluster[2]}"); // "s t r"
                                } else if (clusterLength == 2) {
                                    patterns.Add($"{cluster[0]} {cluster[1]}");             // "s t"
                                }

                                string[] hyphenVariations = { $"{t}", $" {t}" }; // "-", " -"

                                foreach (var consPattern in patterns) {
                                    foreach (var hyphen in hyphenVariations) {
                                        string candidate = $"{consPattern}{hyphen}";
                                        if (TryAddPhoneme(phonemes, ending.tone, candidate, ValidateAlias(candidate, ending.tone))) {
                                            matchedEndingCluster = true;
                                            i += clusterLength - 1;
                                            break;
                                        }
                                    }
                                    if (matchedEndingCluster) break;
                                }
                                if (matchedEndingCluster) break;
                            }
                        }
                    }

                    if (matchedEndingCluster) {
                        continue;
                    }

                    // [c1 c2]
                    var cc1 = $"{cc[i]} {cc[i + 1]}";
                    for (int len = cc[i + 1].Length; len > 0; len--) {
                        string c = cc[i + 1].Substring(0, len);
                        string ccTry = $"{cc[i]} {c}";
                        if (HasOto(ccTry, ending.tone) && !(HasOto(cc1, ending.tone) || HasOto(ValidateAlias(cc1, ending.tone), ending.tone))) {
                            cc1 = ccTry;
                            break;
                        }
                    }

                    bool hasCc1 = HasOto(cc1, ending.tone) || HasOto(ValidateAlias(cc1, ending.tone), ending.tone) ||
                                HasOto($"{cc[i]} {cc[i + 1]}", ending.tone) || HasOto(ValidateAlias($"{cc[i]} {cc[i + 1]}", ending.tone), ending.tone);

                    if (i < cc.Length - 2) {
                        if (hasCc1) {
                            TryAddPhoneme(phonemes, ending.tone, cc1, ValidateAlias(cc1, ending.tone), $"{cc[i]} {cc[i + 1]}", ValidateAlias($"{cc[i]} {cc[i + 1]}", ending.tone));
                        } else {
                            // No [c c] available -> c1 fallback
                            TryAddPhoneme(phonemes, ending.tone,
                                ValidateAlias(AliasFormat($"{cc[i]}", "cc_endB", ending.tone, ""), ending.tone),
                                AliasFormat($"{cc[i]}", "cc_endB", ending.tone, ""),
                                $"{cc[i]} {t}",
                                cc[i]);
                        }
                    } else {
                        // Final consonant pair
                        if (hasCc1) {
                            TryAddPhoneme(phonemes, ending.tone, cc1, ValidateAlias(cc1, ending.tone), $"{cc[i]} {cc[i + 1]}", ValidateAlias($"{cc[i]} {cc[i + 1]}", ending.tone));

                            // Resolve final tail closure for c2
                            TryAddPhoneme(phonemes, ending.tone,
                                ValidateAlias(AliasFormat($"{cc[i + 1]}", "ending", ending.tone, "", t), ending.tone),
                                AliasFormat($"{cc[i + 1]}", "ending", ending.tone, "", t),
                                $"{cc[i + 1]} {t}",
                                ValidateAlias($"{cc[i + 1]} {t}", ending.tone),
                                cc[i + 1]);
                        } else {
                            TryAddPhoneme(phonemes, ending.tone,
                                ValidateAlias(AliasFormat($"{cc[i]}", "cc_endB", ending.tone, ""), ending.tone),
                                AliasFormat($"{cc[i]}", "cc_endB", ending.tone, ""),
                                $"{cc[i]} {t}",
                                cc[i]);

                            TryAddPhoneme(phonemes, ending.tone,
                                ValidateAlias(AliasFormat($"{cc[i + 1]}", "ending", ending.tone, "", t), ending.tone),
                                AliasFormat($"{cc[i + 1]}", "ending", ending.tone, "", t),
                                $"{cc[i + 1]} {t}",
                                ValidateAlias($"{cc[i + 1]} {t}", ending.tone),
                                cc[i + 1]);
                        }
                    }
                }
            }
            return phonemes;
        }
        private string AliasFormat(string alias, string type, int tone, string prevV, string t = "-") {
            var aliasFormats = new Dictionary<string, string[]> {
                { "dynStart", new string[] { "" } },
                { "dynMid", new string[] { "" } },
                { "dynMid_vv", new string[] { "" } },
                { "dynEnd", new string[] { "" } },
                { "startingV", new string[] { "-", "- ", "_", "" } },
                { "vcEx", new string[] { $"{prevV} ", $"{prevV}" } },
                { "vvExtend", new string[] { "", "_", "-", "- " } },
                { "cv", new string[] { "-", "", "- ", "_" } },
                { "cvStart", new string[] { "-", "- ", "_" } },
                { "ending", new string[] { $" {t}", $"{t}"} },
                { "ending_mix", new string[] { $"{t}", $" {t}", "--" } },
                { "cc", new string[] { "", "-", "- ", "_" } },
                { "cc_start", new string[] { "- ", "-", "_" } },
                { "cc_end", new string[] { $" {t}", $"{t}", "" } },
                { "cc_inB", new string[] { "_", "-", "- " } },
                { "cc_endB", new string[] { "_", $"{t}", $" {t}" } },
                { "cc_mix", new string[] { $" {t}", " R", $"{t}", "", "_", $"{t} ", $"{t}" } },
                { "cc1_mix", new string[] { "", " -", "-", " R", "_", "- ", "-" } },
            };

            if (!aliasFormats.ContainsKey(type) && !type.Contains("dynamic")) {
                return alias;
            }

            if (type.Contains("dynStart")) {
                string consonant = "";
                string vowel = "";
                // If the alias contains a space, split it into consonant and vowel
                if (alias.Contains(" ")) {
                    var parts = alias.Split(' ');
                    consonant = parts[0];
                    vowel = parts[1];
                } else {
                    consonant = alias;
                }
                var dynamicVariations = new List<string> {
                    $"- {consonant}{vowel}",        // "- CV"
                    $"- {consonant} {vowel}",       // "- C V"
                    $"-{consonant} {vowel}",        // "-C V"
                    $"-{consonant}{vowel}",         // "-CV"
                    $"-{consonant}_{vowel}",        // "-C_V"
                    $"- {consonant}_{vowel}",       // "- C_V"
                };

                foreach (var variation in dynamicVariations) {
                    if (HasOto(variation, tone)) {
                        return variation;
                    } else if (HasOto(ValidateAlias(variation, tone), tone)) {
                        return ValidateAlias(variation, tone);
                    }
                }
            }

            if (type.Contains("dynMid")) {
                string consonant = "";
                string vowel = "";

                if (alias.Contains(" ")) {
                    var parts = alias.Split(' ');
                    consonant = parts[0];
                    vowel = parts[1];
                } else {
                    consonant = alias;
                }
                var dynamicVariations1 = new List<string> {
                    $"{consonant}{vowel}",    // "CV"
                    $"{consonant} {vowel}",    // "C V"
                    $"{consonant}_{vowel}",    // "C_V"
                };

                foreach (var variation1 in dynamicVariations1) {
                    if (HasOto(variation1, tone)) {
                        return variation1;
                    } else if (HasOto(ValidateAlias(variation1, tone), tone)) {
                        return ValidateAlias(variation1, tone);
                    }
                }
            }

            if (type.Contains("dynEnd")) {
                string consonant = "";
                string vowel = "";

                if (alias.Contains(" ")) {
                    var parts = alias.Split(' ');
                    consonant = parts[1];
                    vowel = parts[0];
                } else {
                    consonant = alias;
                }
                var dynamicVariations1 = new List<string> {
                    $"{vowel}{consonant} -",    // "VC -"
                    $"{vowel} {consonant}-",    // "V C-"
                    $"{vowel}{consonant}-",    // "VC-"
                    $"{vowel} {consonant} -",    // "V C -"
                };

                foreach (var variation1 in dynamicVariations1) {
                    if (HasOto(variation1, tone)) {
                        return variation1;
                    } else if (HasOto(ValidateAlias(variation1, tone), tone)) {
                        return ValidateAlias(variation1, tone);
                    }
                }
            }

            // Get the array of possible alias formats for the specified type if not dynamic
            var formatsToTry = aliasFormats[type];
            int counter = 0;
            foreach (var format in formatsToTry) {
                string aliasFormat;
                if (type.Contains("mix") && counter < 4) {
                    aliasFormat = (counter % 2 == 0) ? $"{alias}{format}" : $"{format}{alias}";
                    counter++;
                } else if (type.Contains("end") || type.Contains("End") && !(type.Contains("dynEnd"))) {
                    aliasFormat = $"{alias}{format}";
                } else {
                    aliasFormat = $"{format}{alias}";
                }

                if (HasOto(aliasFormat, tone)) {
                    return aliasFormat;
                } else if (HasOto(ValidateAlias(aliasFormat, tone), tone)) {
                    return ValidateAlias(aliasFormat, tone);
                }
            }
            return alias;
        }

        protected override string? GetHardcodedFallback(string alias, int tone, HashSet<string> suppressedTokens) {
            // Apply Vowel-Only global fallbacks (skipping suppressed tokens)
            string vAlias = alias;
            if (missingVphonemes != null) {
                foreach (var fb in missingVphonemes.OrderByDescending(f => f.Key.Length)) {
                    if (suppressedTokens.Contains(fb.Key)) continue;
                    vAlias = vAlias.Replace(fb.Key, fb.Value, StringComparison.Ordinal);
                }
            }
            if (!string.Equals(vAlias, alias, StringComparison.Ordinal) && HasOto(vAlias, tone)) return vAlias;

            // Apply Consonant-Only global fallbacks (skipping suppressed tokens)
            string cAlias = alias;
            if (missingCphonemes != null) {
                foreach (var fb in missingCphonemes.OrderByDescending(f => f.Key.Length)) {
                    if (suppressedTokens.Contains(fb.Key)) continue;
                    cAlias = cAlias.Replace(fb.Key, fb.Value, StringComparison.Ordinal);
                }
            }
            if (!string.Equals(cAlias, alias, StringComparison.Ordinal) && HasOto(cAlias, tone)) return cAlias;

            return null;
        }

        // Endings has 50 ticks gap
        protected override bool NoGap => true;
        protected override double GetTransitionBasicLengthMs(string alias, int tone, PhonemeAttributes attr) {
            double otoLength = GetTransitionBasicLengthMsByOto(alias, tone, attr);

            var sortedOverrides = PhonemeOverrides.OrderByDescending(kv => kv.Key.Length);
            foreach (var kvp in sortedOverrides) {
                var symbol = kvp.Key;
                var value = kvp.Value;

                if (Regex.IsMatch(alias, $@"(?<![a-zA-Z]){Regex.Escape(symbol)}(?![a-zA-Z])")) {
                    return GetTransitionBasicLengthMsByConstant() * value;
                }
            }

            return otoLength;
        }
    }
}
