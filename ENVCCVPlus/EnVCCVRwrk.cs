using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using OpenUtau.Api;
using OpenUtau.Core;
using OpenUtau.Core.G2p;
using OpenUtau.Core.Ustx;
using Serilog;

namespace OpenUtau.Plugin.Builtin {
    [Phonemizer("English VCCV Phonemizer", "EN VCCV+", "cubialpha & Mim", language: "EN")]
    // Reworked by cadlaxa for YAML-driven alias validation and reduced hardcoding
    public class ENVCCVRwrk : SyllableBasedPhonemizer {
        protected override string YamlFileName => "envccv_plus.yaml";
        protected override byte[] YamlTemplate => ENVCCVPlus.Resource.envccv;
        protected override string YamlVersion => "1.3";

        public ENVCCVRwrk() {
            vowels = "a,@,u,0,8,I,e,3,A,i,E,O,Q,6,o,1ng,9,&,x,1,Y,L,W,8n,Ang,9l".Split(',');
            consonants = "b,ch,d,dh,f,g,h,j,k,l,m,n,ng,p,r,s,sh,t,th,v,w,y,z,zh,dd,hh,sp,st".Split(',');
            dictionaryReplacements = (
                "ax=x;aa=a;ae=@;ah=u;ao=9;aw=8;ay=I;" +
                "b=b;ch=ch;d=d;dh=dh;eh=e;er=3;ey=A;f=f;g=g;hh=h;hhy=hh;ih=i;iy=E;jh=j;k=k;l=l;m=m;n=n;ng=ng;ow=O;oy=Q;" +
                "p=p;r=r;s=s;sh=sh;t=t;th=th;uh=6;uw=o;v=v;w=w;y=y;z=z;zh=zh;dx=dd;"
            ).Split(';')
             .Select(entry => entry.Split('='))
             .Where(parts => parts.Length == 2 && parts[0] != parts[1])
             .ToDictionary(parts => parts[0], parts => parts[1]);
        }

        // Configurable settings loaded from envccv.yaml
        private bool useConvel = true;
        private uint baseBpm = 120;
        private Dictionary<string, string> vcVowels = new();

        private Dictionary<string, string> vcExceptions = new() {
            { "i ng", "1 ng" },
            { "ing", "1ng" },
            { "0 r", "0r-" },
            { "9r", "0r" },
            { "9r-", "0r-" },
            { "er-", "Ar-" },
            { "er", "Ar" },
            { "@m", "&m" },
            { "@n", "&n" },
            { "@m-", "&m-" },
            { "@n-", "&n-" },
            { "@ ng", "Ang-" },
            { "@ng", "Ang" },
            { "ang", "9ng" },
            { "a ng", "9ng-" },
            { "al", "9l" },
            { "al-", "9l-" },
            { "0 l", "0l-" },
            { "Ol", "0l" },
            { "ir", "Er" },
            { "ir-", "Er-" },
            { "6r-", "or-" },
            { "6r", "or" },
        };

        private Dictionary<string, string> vvExceptions = new() {
            { "o", "w" },
            { "O", "w" },
            { "8", "w" },
            { "W", "w" },
            { "A", "y" },
            { "I", "y" },
            { "Y", "y" },
            { "E", "y" },
            { "Q", "y" },
            { "i", "y" },
            { "3", "r" },
        };

        private Dictionary<string, string> ccFallback = new() {
            { "z", "s" },
            { "g", "k" },
            { "zh", "sh" },
            { "j", "ch" },
            { "b", "p" },
            { "v", "f" },
            { "d", "t" },
            { "dh", "th" },
        };

        private Dictionary<string, string> aliasReplacements = new() {
            { "6r", "3" },
            { "ngk", "nk" },
            { "1ngk", "1nk" },
            { "1ngks", "1nks" },
            { "ing", "1ng" },
            { "hy", "hhy" },
        };

        private Dictionary<string, string> vcccExceptions = new() {
            { "spr", "sp" },
            { "spl", "sp" },
            { "skr", "sk" },
            { "str", "st" },
            { "skw", "sk" },
            { "sky", "sk" },
            { "spy", "sp" },
            { "skt", "sk" },
        };

        private HashSet<string> ccNoParsing = new() { "sk", "sm", "sn", "sp", "st", "hy" };
        private HashSet<string> cccExceptions = new() { "spr", "spl", "skr", "str", "skw", "sky", "spy", "skt" };
        private HashSet<string> stopCs = new() { "b", "d", "g", "k", "p", "t" };
        private HashSet<string> ucvCs = new() { "r", "l", "w", "y", "f" };
        private HashSet<string> starlightccs = new() { "rl", "ll", "nn", "mm" };
        private HashSet<string> splittableAffricates = new() { "tr", "dr" };

        // ConVel state
        private List<UNote> unotes = new();
        private UTrack utrack;
        private int partPos = 0;
        private (Regex pattern, string type)[] patterns;
        private readonly ConcurrentDictionary<string, string> classifyCache = new();
        private int[] syllOfIndex = Array.Empty<int>();

        protected override string[] GetVowels() => vowels;
        protected override string[] GetConsonants() => consonants;
        protected override string GetDictionaryName() => "";
        protected override IG2p[] GetBaseG2ps() => new IG2p[] { new ArpabetG2p() };

        private class VCCVYAMLData {
            public Dictionary<string, string> vcvowels { get; set; }
            public Dictionary<string, string> vcexceptions { get; set; }
            public Dictionary<string, string> vvexceptions { get; set; }
            public Dictionary<string, string> ccfallback { get; set; }
            public Dictionary<string, string> aliasreplacements { get; set; }
            public Dictionary<string, string> vcccexceptions { get; set; }
            public List<string> ccnoparsing { get; set; }
            public List<string> cccexceptions { get; set; }
            public List<string> stopconsonants { get; set; }
            public List<string> ucvconsonants { get; set; }
            public List<string> starlightccs { get; set; }
            public List<string> splittableaffricates { get; set; }
            public bool? useconvel { get; set; }
            public uint? basebpm { get; set; }
        }

        public override void SetSinger(USinger singer) {
            base.SetSinger(singer);
            if (this.singer == null || !this.singer.Loaded) return;

            string file = null;
            if (singer != null && singer.Found && singer.Loaded && !string.IsNullOrEmpty(singer.Location)) {
                file = Path.Combine(singer.Location, YamlFileName);
            } else if (!string.IsNullOrEmpty(PluginDir)) {
                file = Path.Combine(PluginDir, YamlFileName);
            }

            if (string.IsNullOrEmpty(file) || !File.Exists(file)) return;

            try {
                var data = Core.Yaml.DefaultDeserializer.Deserialize<VCCVYAMLData>(File.ReadAllText(file));
                if (data == null) return;

                MergeDict(vcVowels, data.vcvowels, clearFirst: true);
                MergeDict(vcExceptions, data.vcexceptions);
                MergeDict(vvExceptions, data.vvexceptions);
                MergeDict(ccFallback, data.ccfallback);
                MergeDict(aliasReplacements, data.aliasreplacements);
                MergeDict(vcccExceptions, data.vcccexceptions);

                if (data.ccnoparsing != null) ccNoParsing = new HashSet<string>(data.ccnoparsing.Where(s => !string.IsNullOrEmpty(s)));
                if (data.cccexceptions != null) cccExceptions = new HashSet<string>(data.cccexceptions.Where(s => !string.IsNullOrEmpty(s)));
                if (data.stopconsonants != null) stopCs = new HashSet<string>(data.stopconsonants.Where(s => !string.IsNullOrEmpty(s)));
                if (data.ucvconsonants != null) ucvCs = new HashSet<string>(data.ucvconsonants.Where(s => !string.IsNullOrEmpty(s)));
                if (data.starlightccs != null) starlightccs = new HashSet<string>(data.starlightccs.Where(s => !string.IsNullOrEmpty(s)));
                if (data.splittableaffricates != null) splittableAffricates = new HashSet<string>(data.splittableaffricates.Where(s => !string.IsNullOrEmpty(s)));

                if (data.useconvel.HasValue) useConvel = data.useconvel.Value;
                if (data.basebpm.HasValue) baseBpm = data.basebpm.Value;

                patterns = null;
                classifyCache.Clear();
            } catch (Exception ex) {
                Log.Error($"Failed to load vccv specific features from {YamlFileName}: {ex.Message}");
            }
        }

        private static void MergeDict(Dictionary<string, string> target, Dictionary<string, string> source, bool clearFirst = false) {
            if (source == null) return;
            if (clearFirst) target.Clear();
            foreach (var kvp in source) {
                if (!string.IsNullOrEmpty(kvp.Key) && !string.IsNullOrEmpty(kvp.Value)) {
                    target[kvp.Key] = kvp.Value;
                }
            }
        }

        protected override string[]? GetSymbols(Note note) {
            string[]? original = base.GetSymbols(note);
            if (tails.Contains(note.lyric)) {
                return new string[] { note.lyric };
            }
            if (original == null) {
                return null;
            }
            for (int i = 0; i < original.Length; i++) {
                if (dictionaryReplacements.TryGetValue(original[i], out string replaced)) {
                    original[i] = replaced;
                }
            }

            var processed = new List<string>(original.Length);
            foreach (string s in original) {
                if (splittableAffricates.Contains(s) && s.Length == 2
                    && !HasValidOto(s, note.tone)
                    && !HasValidOto($"A {s}", note.tone)) {
                    processed.Add(s[0].ToString());
                    processed.Add(s[1].ToString());
                } else {
                    processed.Add(s);
                }
            }
            return processed.ToArray();
        }

        // ----------------------- Alias Validation Helpers ----------------------- //

        /// <summary>
        /// Checks candidate alias directly, then via ValidateAlias (which pulls envccv.yaml rules).
        /// </summary>
        protected override string ValidateAlias(string alias, int tone = 0) {
            if (string.IsNullOrEmpty(alias)) return alias;
            if (HasOto(alias, tone)) return alias;

            // 1. Let base SyllableBasedPhonemizer apply YAML fallbacks/replacements
            string baseResolved = base.ValidateAlias(alias, tone);
            if (!string.IsNullOrEmpty(baseResolved) && baseResolved != alias) {
                if (HasOto(baseResolved, tone)) return baseResolved;
                alias = baseResolved;
            }

            // 2. Exact VC exception lookup (configurable in envccv.yaml)
            if (vcExceptions.TryGetValue(alias, out string vcMapped) && HasOto(vcMapped, tone)) {
                return vcMapped;
            }

            // 3. Configurable substring/token alias replacements (replaces hardcoded 6r->3, ngk->nk, ing->1ng, etc.)
            string replaced = alias;
            foreach (var kvp in aliasReplacements.OrderByDescending(k => k.Key.Length)) {
                if (!replaced.Contains(kvp.Key)) continue;
                if (kvp.Value.Contains(kvp.Key) && replaced.Contains(kvp.Value)) continue;
                string candidate = replaced.Replace(kvp.Key, kvp.Value);
                if (HasOto(candidate, tone)) return candidate;
                string baseCandidate = base.ValidateAlias(candidate, tone);
                if (!string.IsNullOrEmpty(baseCandidate) && HasOto(baseCandidate, tone)) return baseCandidate;
                replaced = candidate;
            }

            // 4. Configurable consonant voicing fallback for second consonant in CC / V C / C C
            foreach (var kvp in ccFallback) {
                if (alias.EndsWith($" {kvp.Key}")) {
                    string candidate = alias.Substring(0, alias.Length - kvp.Key.Length) + kvp.Value;
                    if (HasOto(candidate, tone)) return candidate;
                }
            }

            return alias;
        }

        private bool HasValidOto(string alias, int tone) {
            if (string.IsNullOrEmpty(alias)) return false;
            string validated = ValidateAlias(alias, tone);
            return !string.IsNullOrEmpty(validated) && HasOto(validated, tone);
        }

        private string? ResolveFirstValidOto(int tone, params string[] candidates) {
            foreach (var raw in candidates) {
                if (string.IsNullOrEmpty(raw)) continue;
                string validated = ValidateAlias(raw, tone);
                if (!string.IsNullOrEmpty(validated) && HasOto(validated, tone)) {
                    return validated;
                }
            }
            return null;
        }

        private string CheckVCExceptions(string vc) {
            return vcExceptions.TryGetValue(vc, out string mapped) ? mapped : vc;
        }

        private bool IsGlide(string consonant) {
            if (string.IsNullOrEmpty(consonant)) return false;
            string validated = ValidateAlias(consonant);
            return liquid.Contains(consonant) || semivowel.Contains(consonant)
                || liquid.Contains(validated) || semivowel.Contains(validated);
        }

        private bool AreSimilarConsonants(string c1, string c2) {
            if (string.IsNullOrEmpty(c1) || string.IsNullOrEmpty(c2)) return false;
            if (c1 == c2) return true;
            if (ccFallback.TryGetValue(c1, out string f1) && f1 == c2) return true;
            if (ccFallback.TryGetValue(c2, out string f2) && f2 == c1) return true;
            return false;
        }

        private string GetPreviousSyllableConsonant(Syllable syllable) {
            if (syllable.PreviousWordCc != null && syllable.PreviousWordCc.Length > 0) {
                return ReplacePhoneme(syllable.PreviousWordCc.Last(), syllable.tone);
            }
            return "";
        }

        private bool TryAddValidPhoneme(List<string> phonemes, int tone, params string[] candidates) {
            string? resolved = ResolveFirstValidOto(tone, candidates);
            if (resolved != null) {
                phonemes.Add(resolved);
                return true;
            }
            return false;
        }

        // ----------------------- Core Phonemization ----------------------- //

        protected override List<string> ProcessSyllable(Syllable syllable) {
            syllable.prevV = tails.Contains(syllable.prevV) ? "" : syllable.prevV;
            string prevV = ReplacePhoneme(syllable.prevV, syllable.tone) ?? "";
            string[] cc = syllable.cc.Select(c => ReplacePhoneme(c, syllable.tone)).ToArray();
            string v = ReplacePhoneme(syllable.v, syllable.vowelTone);
            string[] currentWordCc = syllable.CurrentWordCc.Select(c => ReplacePhoneme(c, syllable.tone)).ToArray();
            string[] previousWordCc = syllable.PreviousWordCc.Select(c => ReplacePhoneme(c, syllable.tone)).ToArray();
            int lastCPrevWord = syllable.prevWordConsonantsCount;
            int lastC = cc.Length - 1;

            string? basePhoneme = null;
            var phonemes = new List<string>();
            Log.Information($"[EnVCCV] merge={mergingReplacements.Count}, split={splittingReplacements.Count}, prevV='{syllable.prevV}', cc=[{string.Join(",", syllable.cc)}], v='{syllable.v}'");

            // --------------------------- STARTING V ------------------------------- //
            if (syllable.IsStartingV) {
                basePhoneme = ResolveFirstValidOto(syllable.vowelTone, $"-{v}", $"_{v}", v) ?? $"-{v}";

                // --------------------------- STARTING VV ------------------------------- //
            } else if (syllable.IsVV) {
                basePhoneme = ResolveFirstValidOto(syllable.vowelTone, $"{prevV}{v}", $"{prevV} {v}");
                if (basePhoneme == null) {
                    if (vvExceptions.TryGetValue(prevV, out string glide) && prevV != v) {
                        TryAddValidPhoneme(phonemes, syllable.vowelTone, $"{prevV} {glide}", $"{prevV}{glide}");
                        basePhoneme = ResolveFirstValidOto(syllable.vowelTone, $"{glide}{v}", $"_{v}", v);
                    }
                    if (basePhoneme == null && vcVowels.ContainsKey(prevV)) {
                        TryAddValidPhoneme(phonemes, syllable.vowelTone, prevV, $"{prevV}-");
                        basePhoneme = ResolveFirstValidOto(syllable.vowelTone, $"_{v}", v);
                    }
                    basePhoneme ??= ResolveFirstValidOto(syllable.vowelTone, $"_{v}", v) ?? v;
                }

                // --------------------------- STARTING CV ------------------------------- //
            } else if (syllable.IsStartingCVWithOneConsonant) {
                basePhoneme = ResolveFirstValidOto(syllable.tone, $"-{cc[0]}{v}", $"{cc[0]}{v}", $"_{v}", v)
                    ?? $"-{cc[0]}{v}";

                // --------------------------- STARTING CCV ------------------------------- //
            } else if (syllable.IsStartingCVWithMoreThanOneConsonant) {
                basePhoneme = ResolveFirstValidOto(syllable.tone, $"_{cc.Last()}{v}", $"{cc.Last()}{v}", $"_{v}", v)
                    ?? $"{cc.Last()}{v}";

                string? matchedCluster = null;
                if (cc.Length == 2) {
                    matchedCluster = ResolveFirstValidOto(syllable.tone, $"-{cc[0]}{cc[1]}{v}", $"{cc[0]}{cc[1]}{v}");
                    if (matchedCluster != null) {
                        basePhoneme = matchedCluster;
                    }
                } else if (cc.Length == 3) {
                    matchedCluster = ResolveFirstValidOto(syllable.tone, $"-{cc[0]}{cc[1]}{cc[2]}{v}", $"{cc[0]}{cc[1]}{cc[2]}{v}");
                    if (matchedCluster != null) {
                        basePhoneme = matchedCluster;
                    } else {
                        string? ccc = ResolveFirstValidOto(syllable.tone, $"-{cc[0]}{cc[1]}{cc[2]}", $"{cc[0]}{cc[1]}{cc[2]}");
                        if (ccc != null) {
                            phonemes.Add(ccc);
                            matchedCluster = ccc;
                            if (IsGlide(cc[2])) glides(ccc);
                        }
                    }
                }

                if (matchedCluster == null) {
                    for (int i = 0; i < lastC; i++) {
                        string pair = $"{cc[i]}{cc[i + 1]}";
                        string? resolvedCc = i == 0
                            ? ResolveFirstValidOto(syllable.tone, $"-{pair}", pair, $"{pair}-", $"{cc[i]} {cc[i + 1]}")
                            : ResolveFirstValidOto(syllable.tone, pair, $"{pair}-", $"{cc[i]} {cc[i + 1]}");
                        if (resolvedCc != null) {
                            phonemes.Add(resolvedCc);
                            if (IsGlide(cc[i + 1])) glides(resolvedCc);
                        }
                    }
                }

                // --------------------------- VCV (1 CONSONANT) ------------------------------- //
            } else if (syllable.IsVCVWithOneConsonant) {
                string c = cc[0];
                basePhoneme = ResolveFirstValidOto(syllable.vowelTone, $"{c}{v}", $"_{v}", v) ?? $"{c}{v}";

                // Single consonant (cc.Length == 1): always prefer [V C] (e.g. "u b" + "bu", "a b" + "ba"),
                // falling back to [VC] only if [V C] is missing from the bank.
                string vc = ResolveFirstValidOto(
                    syllable.vowelTone,
                    $"{prevV} {c}",
                    CheckVCExceptions($"{prevV} {c}"),
                    $"{prevV}{c}",
                    CheckVCExceptions($"{prevV}{c}"))
                    ?? $"{prevV} {c}";

                // Previous-word single r/l coda split: e.g. [ar-] [r v]
                if (lastCPrevWord == 1 && currentWordCc.Length == 0 && previousWordCc.Length > 0) {
                    string prevWordLast = previousWordCc.Last();
                    if (prevWordLast == "r" || prevWordLast == "l") {
                        string? splitVc = ResolveFirstValidOto(syllable.vowelTone, $"{prevV}{prevWordLast}-");
                        string? splitCv = ResolveFirstValidOto(syllable.vowelTone, $"{prevWordLast} {v}");
                        if (splitVc != null) vc = splitVc;
                        if (splitVc != null && splitCv != null) basePhoneme = splitCv;
                    }
                }

                string? extraCc = null;
                if (!HasValidOto(vc, syllable.vowelTone) && vcVowels.TryGetValue(prevV, out string subVowel)) {
                    vc = ValidateAlias($"{prevV}-", syllable.vowelTone);
                    extraCc = ResolveFirstValidOto(syllable.vowelTone, $"{subVowel} {c}", $"{subVowel}{c}");
                }

                phonemes.Add(ValidateAlias(CheckVCExceptions(vc), syllable.vowelTone));
                if (!string.IsNullOrEmpty(extraCc)) {
                    phonemes.Add(extraCc);
                }

                // --------------------------- VCV (2+ CONSONANTS) ------------------------------- //
            } else if (syllable.IsVCVWithMoreThanOneConsonant) {
                basePhoneme = ResolveFirstValidOto(syllable.vowelTone, $"{cc.Last()}{v}", $"_{v}", v) ?? $"{cc.Last()}{v}";

                if (cc.Length == 2) {
                    ProcessTwoConsonants(syllable, prevV, cc, v, lastCPrevWord, phonemes, ref basePhoneme);
                } else {
                    ProcessManyConsonants(syllable, prevV, cc, v, lastCPrevWord, phonemes, ref basePhoneme);
                }
            }

            if (basePhoneme != null) {
                basePhoneme = ValidateAlias(basePhoneme, syllable.vowelTone);
                if (!HasOto(basePhoneme, syllable.vowelTone)) {
                    string fallback = cc.Length > 0 ? $"{cc.Last()}{v}" : v;
                    basePhoneme = ResolveFirstValidOto(syllable.vowelTone, fallback, $"_{v}", v) ?? fallback;
                }
                phonemes.Add(basePhoneme);
            }

            return phonemes;
        }

        private void ProcessTwoConsonants(
            Syllable syllable,
            string prevV,
            string[] cc,
            string v,
            int lastCPrevWord,
            List<string> phonemes,
            ref string? basePhoneme) {
            int tone = syllable.vowelTone;
            string c0 = cc[0];
            string c1 = cc[1];
            string cluster = $"{c0}{c1}";

            // 1. Unparsed onset cluster (e.g. sk, sm, sn, sp, st, hy) — only when both [V CC] and [CCV] exist;
            //    otherwise fall through and split into diphones.
            if (cc.Length - lastCPrevWord > 1 && ccNoParsing.Contains(cluster)) {
                string? ccv = ResolveFirstValidOto(tone, $"{cluster}{v}", $"-{cluster}{v}");
                string? vcCluster = ResolveFirstValidOto(tone, $"{prevV} {cluster}", $"{prevV}{cluster}");
                if (ccv != null && vcCluster != null) {
                    phonemes.Add(vcCluster);
                    basePhoneme = ccv;
                    return;
                }
            }

            // 2. [VC C] shortcut (e.g. "ab t", "1ng k")
            string? vccShortcut = ResolveFirstValidOto(tone, CheckVCExceptions($"{prevV}{c0} {c1}"), $"{prevV}{c0} {c1}");
            if (vccShortcut != null) {
                phonemes.Add(vccShortcut);
                return;
            }

            // 3. Glide/onset cluster: ba [a b] [br] [_ru]
            if (lastCPrevWord != 1 && ucvCs.Contains(c1) && !starlightccs.Contains(cluster)) {
                string? ccOnset = ResolveFirstValidOto(tone, cluster, $"{cluster}-");
                if (ccOnset != null) {
                    string? vc = lastCPrevWord == cc.Length
                        ? ResolveFirstValidOto(tone, $"{prevV}{c0}-", CheckVCExceptions($"{prevV}{c0}-"), $"{prevV} {c0}", $"{prevV}{c0}")
                        : ResolveFirstValidOto(tone, $"{prevV} {c0}", $"{prevV}{c0}", $"{prevV}{c0}-");
                    phonemes.Add(vc ?? ValidateAlias($"{prevV} {c0}", tone));
                    phonemes.Add(ccOnset);
                    basePhoneme = ResolveFirstValidOto(tone,
                        lastCPrevWord == cc.Length && stopCs.Contains(c1) ? $"-{v}" : $"_{c1}{v}",
                        $"{c1}{v}",
                        $"_{v}",
                        v) ?? $"{c1}{v}";
                    if (IsGlide(c1)) glides(ccOnset);
                    return;
                }
            }

            // 4. Core VCCV rule:
            //    When VC- is used, prefer CC- then CC (then C C), and if CC- ends the transition, prefer starting -CV.
            //    Example: [i t-][ts-][-dA] or [i ts-][-dA]
            string? ccTransition = ccNoParsing.Contains(cluster)
                ? ResolveFirstValidOto(tone, cluster, $"{cluster}-", $"{c0} {c1}")
                : ResolveFirstValidOto(tone, $"{cluster}-", cluster, $"{c0} {c1}");
            if (ccTransition != null) {
                string? vc = ResolveFirstValidOto(tone, $"{prevV}{c0}-", CheckVCExceptions($"{prevV}{c0}-"), $"{prevV}{c0}", $"{prevV} {c0}");

                if (vc == null && vcVowels.TryGetValue(prevV, out string subVowel)) {
                    phonemes.Add(ValidateAlias($"{prevV}-", tone));
                    TryAddValidPhoneme(phonemes, tone, $"{subVowel}{c0}-", $"{subVowel}{c0}", $"{subVowel} {c0}");
                    phonemes.Add(ccTransition);
                } else {
                    phonemes.Add(vc ?? ValidateAlias($"{prevV}{c0}-", tone));
                    phonemes.Add(ccTransition);
                }

                if (ccTransition.EndsWith("-")) {
                    basePhoneme = ResolveFirstValidOto(tone, $"-{c1}{v}", $"{c1}{v}", $"_{v}", v) ?? basePhoneme;
                }
                return;
            }

            // 5. Fallback: ba [ab] [da]
            string? vcFallback = ResolveFirstValidOto(tone, $"{prevV}{c0}", CheckVCExceptions($"{prevV}{c0}"), $"{prevV} {c0}", $"{prevV}{c0}-");
            if (vcFallback != null) {
                phonemes.Add(vcFallback);
                return;
            }

            if (vcVowels.TryGetValue(prevV, out string subV)) {
                phonemes.Add(ValidateAlias($"{prevV}-", tone));
                TryAddValidPhoneme(phonemes, tone, $"{subV}{c0}", $"{subV}{c0}-", $"{subV} {c0}");
                return;
            }

            phonemes.Add(ValidateAlias($"{prevV}{c0}", tone));
        }

        private void ProcessManyConsonants(
            Syllable syllable,
            string prevV,
            string[] cc,
            string v,
            int lastCPrevWord,
            List<string> phonemes,
            ref string? basePhoneme) {
            int tone = syllable.vowelTone;
            int startingC = 0;
            int lastCForLoop = cc.Length - 1;
            bool leadingCBeforeCluster = false;

            string tail3 = $"{cc[cc.Length - 3]}{cc[cc.Length - 2]}{cc[cc.Length - 1]}";
            string tail2 = $"{cc[cc.Length - 2]}{cc[cc.Length - 1]}";
            bool dontParse = false;

            // 1. 3-consonant onset cluster (e.g. spr, spl, skr, str, ...) — only if the cluster/CCV exists;
            //    otherwise fall through and split into diphones.
            bool hasTail3Cluster = HasValidOto(tail3, tone) || HasValidOto($"{tail3}-", tone)
                || HasValidOto($"{tail3}{v}", tone) || HasValidOto($"-{tail3}{v}", tone);
            if (cccExceptions.Contains(tail3) && cc.Length - 3 >= lastCPrevWord && hasTail3Cluster) {
                string? vc = null;
                if (cc.Length == 3 && vcccExceptions.TryGetValue(tail3, out string vccPrefix)) {
                    vc = ResolveFirstValidOto(tone, $"{prevV} {vccPrefix}", $"{prevV}{vccPrefix}", $"{prevV}{cc[0]}-", $"{prevV}{cc[0]}");
                } else if (cc.Length == 4) {
                    if (HasValidOto($"{cc[0]} {cc[1]}", tone)) {
                        vc = ResolveFirstValidOto(tone, $"{prevV}{cc[0]}-", $"{prevV}{cc[0]}", $"{prevV} {cc[0]}");
                        leadingCBeforeCluster = true;
                    } else {
                        vc = ResolveFirstValidOto(tone, $"{prevV}{cc[0]}", $"{prevV}{cc[0]}-", $"{prevV} {cc[0]}");
                        lastCForLoop = 0;
                    }
                } else {
                    vc = vcVowels.ContainsKey(prevV)
                        ? ValidateAlias($"{prevV}-", tone)
                        : ResolveFirstValidOto(tone, $"{prevV}{cc[0]}-", $"{prevV}{cc[0]}", $"{prevV} {cc[0]}");
                }

                phonemes.Add(vc ?? ValidateAlias($"{prevV}{cc[0]}-", tone));
                startingC = 0;
                lastCForLoop -= 2;

                if (IsGlide(cc.Last())) glides(tail3);
            } else {
                // 2. Trailing 2-consonant unparsed onset (sk, sm, sn, sp, st, hy) — only if the CCV exists;
                //    otherwise leave dontParse = false so the cluster splits into diphones.
                string? tail2CcvDash = ResolveFirstValidOto(tone, $"-{tail2}{v}");
                string? tail2CcvPlain = ResolveFirstValidOto(tone, $"{tail2}{v}");
                bool hasTail2Ccv = tail2CcvDash != null || tail2CcvPlain != null;

                if (cc.Length - lastCPrevWord > 1 && ccNoParsing.Contains(tail2) && hasTail2Ccv) {
                    dontParse = true;
                    if (IsGlide(cc[1])) glides(tail2);
                }

                if (dontParse) {
                    string? vccJoined = ResolveFirstValidOto(tone, $"{prevV}{cc[0]} {tail2}");
                    if (cc.Length == 3 && vccJoined != null) {
                        phonemes.Add(vccJoined);
                        basePhoneme = tail2CcvPlain ?? tail2CcvDash!;
                        startingC = cc.Length - 1;
                    } else {
                        phonemes.Add(ResolveFirstValidOto(tone, $"{prevV}{cc[0]}-", CheckVCExceptions($"{prevV}{cc[0]}") + "-", $"{prevV} {cc[0]}")
                            ?? ValidateAlias($"{prevV}{cc[0]}-", tone));
                        if (cc.Length == 3 && TryAddValidPhoneme(phonemes, tone, $"{cc[0]} {tail2}")) {
                            basePhoneme = tail2CcvPlain ?? tail2CcvDash!;
                            startingC = cc.Length - 1;
                        } else {
                            // Prefer -CCV (e.g. -spE, -smI, -hhyo) after VC- when no [C CC] transition directly precedes it
                            basePhoneme = tail2CcvDash ?? tail2CcvPlain!;
                            startingC = 0;
                        }
                    }
                } else {
                    // 3. Try [VCC C] and [VC C] shortcuts (e.g. "&n d", "@n d") before falling back to [VC-] / [VC] / [V C]
                    string vcBase = CheckVCExceptions($"{prevV}{cc[0]}");
                    string? vccShortcut = ResolveFirstValidOto(
                        tone,
                        CheckVCExceptions($"{prevV}{cc[0]}{cc[1]} {cc[2]}"),
                        $"{prevV}{cc[0]}{cc[1]} {cc[2]}",
                        CheckVCExceptions($"{prevV}{cc[0]}{cc[1]}"),
                        $"{prevV}{cc[0]}{cc[1]}");
                    if (vccShortcut != null) {
                        phonemes.Add(vccShortcut);
                        startingC = 2;
                    } else {
                        string? vcCShortcut = ResolveFirstValidOto(
                            tone,
                            $"{vcBase} {cc[1]}",
                            $"{prevV}{cc[0]} {cc[1]}");
                        if (vcCShortcut != null) {
                            phonemes.Add(vcCShortcut);
                            startingC = 1;
                        } else {
                            string? vc = vcVowels.ContainsKey(prevV)
                                ? ValidateAlias($"{prevV}-", tone)
                                : ResolveFirstValidOto(
                                    tone,
                                    $"{prevV}{cc[0]}-",
                                    vcBase + "-",
                                    $"{prevV}{cc[0]}",
                                    $"{prevV} {cc[0]}");
                            phonemes.Add(vc ?? ValidateAlias($"{prevV}{cc[0]}-", tone));
                            startingC = 0;
                        }
                    }
                }
            }

            // 4. Emit internal consonant transitions:
            //    - After VC- or CC-, if the bank has starting [-CC] for the final pair (e.g. -sm, -sp),
            //      prefer [VC-/CC-] [-CC] [CV] (e.g. [Al-][lz-][-sm][mI], [oj-][-sp][pE]).
            //    - Exception for liquid consonants: prefer [CC] / [C C] after VC- when available.
            //    - Otherwise prefer [CC-] -> [CC] -> [C C].
            for (int i = startingC; i < lastCForLoop; i++) {
                if (dontParse && i == cc.Length - 2) continue;

                if (vcVowels.TryGetValue(prevV, out string subVowel) && phonemes.Count == 1) {
                    TryAddValidPhoneme(phonemes, tone, $"{subVowel}{cc[i]}-", $"{subVowel}{cc[i]}", $"{subVowel} {cc[i]}");
                }

                bool prevEndsWithDash = phonemes.Count > 0 && phonemes[phonemes.Count - 1].EndsWith("-");
                bool isLiquidC = liquid.Contains(cc[i]) || liquid.Contains(ValidateAlias(cc[i]));
                string? transition = null;

                if (dontParse && i == cc.Length - 3) {
                    string? cToCluster = ResolveFirstValidOto(tone, $"{cc[i]} {cc[i + 1]}{cc[i + 2]}");
                    if (cToCluster != null) {
                        transition = cToCluster;
                        basePhoneme = ResolveFirstValidOto(tone, $"{tail2}{v}", $"-{tail2}{v}") ?? basePhoneme;
                    } else if (prevEndsWithDash && isLiquidC) {
                        // After VC- on a liquid consonant, insert [c c] bridge if available (e.g. [Ar-] [r h] / [r hh] [-hhyo])
                        string? liquidBridge = ResolveFirstValidOto(tone, $"{cc[i]} {cc[i + 1]}", $"{cc[i]} {ValidateAlias(cc[i + 1], tone)}");
                        basePhoneme = ResolveFirstValidOto(tone, $"-{tail2}{v}", $"{tail2}{v}") ?? basePhoneme;
                        if (liquidBridge != null) {
                            transition = liquidBridge;
                        } else {
                            continue;
                        }
                    } else {
                        // No [C CC] bridge -> keep -CCV (e.g. -smI, -spE, -hhyo) so the transition stays clean
                        basePhoneme = ResolveFirstValidOto(tone, $"-{tail2}{v}", $"{tail2}{v}") ?? basePhoneme;
                        continue;
                    }
                } else if (!dontParse && i == cc.Length - 3 && i + 1 >= lastCPrevWord && HasValidOto(tail2, tone)) {
                    if (prevEndsWithDash && isLiquidC) {
                        // After VC- on a liquid consonant, still emit [c c] bridge if available (e.g. [Ar-] [r h] [hhy] [_yo])
                        string? liquidBridge = ResolveFirstValidOto(tone, $"{cc[i]} {cc[i + 1]}", $"{cc[i]} {ValidateAlias(cc[i + 1], tone)}");
                        if (liquidBridge != null) {
                            transition = liquidBridge;
                        } else {
                            continue;
                        }
                    } else {
                        // Skip the cross-word [C C] bridge (e.g. "z s" / "j s") and jump straight to plain [CC] [CV]
                        // (never starting [-CC] mid-word) so we get [Al-][lz][sm][mI] and [oj-][sp][pE].
                        continue;
                    }
                } else if (!dontParse && i == cc.Length - 2 && (prevEndsWithDash || i >= lastCPrevWord)) {
                    // Word-initial onset cluster (currentWordCc >= 2) or final pair after VC-/CC-:
                    // use plain [CC] + [CV], never starting [-CC] mid-word and never [sm-] [-mI] for onset clusters.
                    string? plainCc = ResolveFirstValidOto(tone, $"{cc[i]}{cc[i + 1]}");
                    if (plainCc != null) {
                        transition = plainCc;
                        basePhoneme = ResolveFirstValidOto(tone, $"{cc.Last()}{v}", $"_{cc.Last()}{v}", $"_{v}", v) ?? basePhoneme;
                    } else if (i >= lastCPrevWord || isLiquidC) {
                        transition = ResolveFirstValidOto(tone, $"{cc[i]} {cc[i + 1]}", $"{cc[i]}{cc[i + 1]}-");
                    } else {
                        transition = ResolveFirstValidOto(tone, $"{cc[i]}{cc[i + 1]}-", $"{cc[i]} {cc[i + 1]}");
                    }
                } else if (prevEndsWithDash && isLiquidC && i + 1 >= lastCPrevWord) {
                    // After VC- on a liquid consonant crossing the word boundary: prefer C C (e.g. r s, r h), then CC-, then CC.
                    transition = ResolveFirstValidOto(tone, $"{cc[i]} {cc[i + 1]}", $"{cc[i]}{cc[i + 1]}-", $"{cc[i]}{cc[i + 1]}");
                } else if (prevEndsWithDash) {
                    // After VC- or CC-, prefer C C, then CC-, then CC
                    transition = ResolveFirstValidOto(tone, $"{cc[i]} {cc[i + 1]}", $"{cc[i]}{cc[i + 1]}-", $"{cc[i]}{cc[i + 1]}");
                } else if (i == lastCPrevWord - 1 || (leadingCBeforeCluster && i == 0)) {
                    transition = ResolveFirstValidOto(tone, $"{cc[i]} {cc[i + 1]}", $"{cc[i]}{cc[i + 1]}-", $"{cc[i]}{cc[i + 1]}");
                } else {
                    transition = ResolveFirstValidOto(tone, $"{cc[i]}{cc[i + 1]}-", $"{cc[i]}{cc[i + 1]}", $"{cc[i]} {cc[i + 1]}");
                }

                if (transition != null) {
                    // Don't add a duplicate CC when a CC- (or matching base) was already emitted
                    string norm = transition.TrimEnd('-');
                    bool alreadyAdded = phonemes.Count > 0 && phonemes[phonemes.Count - 1].TrimEnd('-') == norm;
                    if (!alreadyAdded) {
                        phonemes.Add(transition);
                        if (IsGlide(cc[i + 1])) glides(transition);
                        // If a CC- transition was emitted, stop before adding an overlapping CC so the consonant isn't doubled
                        if (transition.EndsWith("-") && i == lastCForLoop - 1) {
                            break;
                        }
                    }
                }
            }

            // 3-consonant onset cluster (e.g. spl, skr):
            // prefer -CCV/CCV if the bank has it; otherwise emit [CCC] + [_CV] (e.g. [spl] [_li], [spl] [_lo]).
            bool isTail3Cluster = cccExceptions.Contains(tail3);
            string? tail3Ccv = isTail3Cluster
                ? ResolveFirstValidOto(tone, $"-{tail3}{v}", $"{tail3}{v}", $"-{tail2}{v}", $"{tail2}{v}")
                : null;
            bool addedTail3 = false;
            if (isTail3Cluster && tail3Ccv != null) {
                basePhoneme = tail3Ccv;
            } else if (isTail3Cluster) {
                string normTail3 = tail3.TrimEnd('-');
                if (phonemes.Count == 0 || phonemes[phonemes.Count - 1].TrimEnd('-') != normTail3) {
                    addedTail3 = TryAddValidPhoneme(phonemes, tone, tail3, $"{tail3}-");
                }
            }

            // If the final transition before the base phoneme ends with '-', prefer starting -CV / -CCV;
            // after a split CCC cluster (e.g. spl), prefer [_CV] then [CV].
            bool lastIsDash = phonemes.Count > 0 && phonemes[phonemes.Count - 1].EndsWith("-");
            if (isTail3Cluster && tail3Ccv != null) {
                basePhoneme = tail3Ccv;
            } else if (addedTail3 && !lastIsDash) {
                basePhoneme = ResolveFirstValidOto(tone, $"_{cc.Last()}{v}", $"{cc.Last()}{v}", $"_{v}", v) ?? basePhoneme;
            } else if (lastIsDash) {
                if (dontParse) {
                    basePhoneme = ResolveFirstValidOto(tone, $"-{tail2}{v}", $"{tail2}{v}") ?? basePhoneme;
                } else {
                    basePhoneme = ResolveFirstValidOto(tone, $"-{cc.Last()}{v}", $"_{cc.Last()}{v}", $"{cc.Last()}{v}", $"_{v}", v) ?? basePhoneme;
                }
            } else if (cc.Length - lastCPrevWord - 1 > 0 && !dontParse) {
                basePhoneme = ResolveFirstValidOto(tone, $"_{cc.Last()}{v}", $"{cc.Last()}{v}", $"_{v}", v) ?? $"{cc.Last()}{v}";
            }
        }

        // ----------------------- Ending Phonemization ----------------------- //

        protected override List<string> ProcessEnding(Ending ending) {
            string[] cc = ending.cc.Select(c => ReplacePhoneme(c, ending.tone)).ToArray();
            string v = ReplacePhoneme(ending.prevV, ending.tone);
            var phonemes = new List<string>();

            Log.Information($"[EnVCCV Ending] prevV='{ending.prevV}', cc=[{string.Join(",", ending.cc)}], tail='{ending.tail}'");
            Log.Information($"[EnVCCV Rules] hasU={GetVowels().Contains("u", StringComparer.Ordinal)} | " +
    string.Join(" | ", mergingReplacements
        .Where(r => r.FromList.Contains("k") || r.FromList.Contains("null"))
        .Select(r => $"[{string.Join(",", r.FromList)}]->[{string.Join(",", r.ToList)}]@{r.where}")));

            if (ending.IsEndingV) {
                TryAddValidPhoneme(phonemes, ending.tone, $"{v}-", v);
                return phonemes;
            }

            bool hasVcVowel = vcVowels.TryGetValue(v, out string subVowel);

            // --------------------------- ENDING VC ------------------------------- //
            if (ending.IsEndingVCWithOneConsonant) {
                string rawVc = $"{v}{cc[0]}";
                string? vc = ResolveFirstValidOto(ending.tone, CheckVCExceptions(rawVc) + "-", $"{rawVc}-", rawVc, $"{v} {cc[0]}");
                if (vc != null) {
                    phonemes.Add(vc);
                } else if (hasVcVowel) {
                    phonemes.Add(ValidateAlias($"{v}-", ending.tone));
                    TryAddValidPhoneme(phonemes, ending.tone, $"{subVowel}{cc[0]}-", $"{subVowel}{cc[0]}", $"{subVowel} {cc[0]}");
                } else {
                    phonemes.Add(ValidateAlias(CheckVCExceptions(rawVc) + "-", ending.tone));
                }
                return phonemes;
            }

            // --------------------------- ENDING VCC+ ------------------------------- //
            int startingC = 0;
            if (hasVcVowel) {
                phonemes.Add(ValidateAlias($"{v}-", ending.tone));
            } else {
                string? matched = null;
                if (cc.Length > 2) {
                    string vccc = $"{v}{cc[0]}{cc[1]}{cc[2]}-";
                    matched = ResolveFirstValidOto(ending.tone, vccc, CheckVCExceptions(vccc));
                    if (matched != null) {
                        phonemes.Add(matched);
                        startingC = 2;
                    } else {
                        string? ccc = ResolveFirstValidOto(ending.tone, $"{cc[0]}{cc[1]}{cc[2]}-");
                        if (ccc != null) {
                            TryAddValidPhoneme(phonemes, ending.tone, $"{v}{cc[0]}-", CheckVCExceptions($"{v}{cc[0]}") + "-", $"{v}{cc[0]}");
                            phonemes.Add(ccc);
                            startingC = 2;
                            matched = ccc;
                        }
                    }
                }

                if (matched == null) {
                    string vcc = $"{v}{cc[0]}{cc[1]}-";
                    matched = ResolveFirstValidOto(ending.tone, vcc, CheckVCExceptions(vcc), $"{v} {cc[0]}{cc[1]}");
                    if (matched != null) {
                        phonemes.Add(matched);
                        startingC = 1;
                    } else {
                        string rawVc = $"{v}{cc[0]}";
                        phonemes.Add(ResolveFirstValidOto(ending.tone, CheckVCExceptions(rawVc) + "-", $"{rawVc}-", rawVc, $"{v} {cc[0]}")
                            ?? ValidateAlias(CheckVCExceptions(rawVc) + "-", ending.tone));
                        startingC = 0;
                    }
                }
            }

            for (int i = startingC; i < cc.Length - 1; i++) {
                if (hasVcVowel && phonemes.Count == 1) {
                    TryAddValidPhoneme(phonemes, ending.tone, $"{subVowel}{cc[i]}-", $"{subVowel}{cc[i]}", $"{subVowel} {cc[i]}");
                }

                // Prefer cc- or cc, then c c, then release fallback (cx)
                string? currentCc = ResolveFirstValidOto(
                    ending.tone,
                    $"{cc[i]}{cc[i + 1]}-",
                    $"{cc[i]}{cc[i + 1]}",
                    $"{cc[i]} {cc[i + 1]}");

                if (currentCc != null) {
                    phonemes.Add(currentCc);
                } else {
                    TryAddValidPhoneme(phonemes, ending.tone, $"{cc[i]}x");
                    if (i == cc.Length - 2) {
                        TryAddValidPhoneme(phonemes, ending.tone, $"{cc[i + 1]}x");
                    }
                }
            }

            return phonemes;
        }

        // ----------------------- Setup & ConVel ----------------------- //

        public override void SetUp(Note[][] notes, UProject project, UTrack track) {
            base.SetUp(notes, project, track);
            utrack = track;

            var firstNote = notes.FirstOrDefault(n => n.Length > 0)?[0];
            int firstNotePos = firstNote?.position ?? 0;

            int trackNo = project.tracks.IndexOf(track);
            var parts = project.parts.OfType<UVoicePart>()
                .Where(p => trackNo < 0 || p.trackNo == trackNo)
                .ToList();

            var part = parts.FirstOrDefault(p => firstNotePos >= p.position && firstNotePos < p.position + p.Duration)
                       ?? parts.FirstOrDefault();

            if (part != null && part.notes.Count > 0) {
                partPos = part.position;
                unotes = part.notes.OrderBy(n => n.position).ToList();
                return;
            }

            partPos = 0;
            unotes = notes.SelectMany(group => group)
                .Select(n => new UNote {
                    position = n.position,
                    duration = n.duration,
                    tone = n.tone,
                    lyric = n.lyric
                })
                .OrderBy(n => n.position)
                .ToList();
        }

        private void InitPatterns() {
            if (patterns != null) return;
            string Alt(IEnumerable<string> symbols) =>
                $"({string.Join("|", symbols.Select(Regex.Escape).OrderByDescending(s => s.Length))})";

            string V = Alt(vowels);
            string C = Alt(consonants);
            string C2 = Alt(ucvCs);

            patterns = new (Regex pattern, string type)[] {
                (new Regex($@"^-{V}$"),       "-V"),
                (new Regex($@"^_{V}$"),       "_V"),
                (new Regex($@"^{V}-$"),       "V-"),
                (new Regex($@"^-{C}{V}$"),    "-CV"),
                (new Regex($@"^-{C}{C2}$"),   "-CC"),
                (new Regex($@"^_{C}{V}$"),    "_CV"),
                (new Regex($@"^{V}{C}{C}-$"), "VCC-"),
                (new Regex($@"^{V}{C}{C}$"),  "VCC"),
                (new Regex($@"^{V}{C}-$"),    "VC-"),
                (new Regex($@"^{C}{C}-$"),    "CC-"),
                (new Regex($@"^{V} {C}$"),    "V C"),
                (new Regex($@"^{C} {C}$"),    "C C"),
                (new Regex($@"^{V}{C} {C}$"), "VC C"),
                (new Regex($@"^{V}{C}$"),     "VC"),
                (new Regex($@"^{C}{C2}$"),    "onsetCC"),
                (new Regex($@"^{C}{C}$"),     "codaCC"),
                (new Regex($@"^{C}{V}$"),     "CV"),
                (new Regex($@"^{V}$"),        "V"),
            };
        }

        private string Classify(string alias) {
            return classifyCache.GetOrAdd(alias, a => {
                if (starlightccs.Contains(a)) return "codaCC";
                InitPatterns();
                foreach (var (pattern, type) in patterns) {
                    if (pattern.IsMatch(a)) return type;
                }
                return "Unknown";
            });
        }

        private static bool IsTransition(string type) => type switch {
            "VC" or "V C" or "VC-" or "VCC" or "VCC-" or "codaCC" or "C C" or "VC C" or "V-" or "CC-" => true,
            _ => false,
        };

        private bool IsBaseAlias(string alias) {
            if (string.IsNullOrEmpty(alias)) return false;
            return Classify(alias) switch {
                "-V" or "_V" or "V" or "-CV" or "_CV" or "CV" => true,
                "Unknown" => vowels.Any(v => alias.EndsWith(v)),
                _ => false,
            };
        }

        private float CalcConvel(UNote note) {
            if (note == null) return 100f;
            int absTick = partPos + note.position;
            float bpm = timeAxis != null ? (float)timeAxis.GetBpmAtTick(absTick) : 120f;
            float baseConvel = 100f * (bpm / baseBpm);
            var trackVel = utrack?.TrackExpressions?.FirstOrDefault(e => e.abbr == "vel");
            float velMin = trackVel?.min ?? 0f;
            float velMax = trackVel?.max ?? 200f;

            float finalConvel = note.duration >= 480
                ? baseConvel + (50f - 100f * ((float)note.duration / 960f))
                : baseConvel + (100f - 100f * ((float)note.duration / 480f));

            return Math.Clamp(finalConvel, velMin, velMax);
        }

        private (UNote? un, UNote? unNext) UNoteAt(int absPos) {
            if (unotes.Count == 0) return (null, null);
            int relPos = absPos - partPos;
            var un = unotes.LastOrDefault(n => n.position <= relPos) ?? unotes[0];
            int idx = unotes.IndexOf(un);
            return (un, idx + 1 < unotes.Count ? unotes[idx + 1] : null);
        }

        public override Result Process(Note[] notes, Note? prev, Note? next, Note? prevNeighbour, Note? nextNeighbour, Note[] prevs) {
            var result = base.Process(notes, prev, next, prevNeighbour, nextNeighbour, prevs);
            if (unotes.Count == 0 || !useConvel || result.phonemes == null) return result;

            Note GetNoteForPhoneme(Phoneme phoneme, Note[] currentNotes) {
                int absPos = currentNotes[0].position + phoneme.position;
                return currentNotes.FirstOrDefault(
                    n => n.position <= absPos && absPos < n.position + n.duration,
                    currentNotes[0]);
            }

            var (curUN, nextUN) = UNoteAt(notes[0].position);
            int curIdx = unotes.IndexOf(curUN);
            var prevUN = curIdx > 0 ? unotes[curIdx - 1] : null;

            float? prevVel = prevUN != null ? CalcConvel(prevUN) : null;
            float? nextVel = nextUN != null ? CalcConvel(nextUN) : null;

            for (int i = 0; i < result.phonemes.Length; i++) {
                var phoneme = result.phonemes[i];
                if (phoneme.phoneme == null) continue;

                int absPos = notes[0].position + phoneme.position;
                var (phonemeUN, _) = UNoteAt(absPos);
                float noteVel = CalcConvel(phonemeUN);

                if (i < result.phonemes.Length - 1 && result.phonemes[i + 1].phoneme != null) {
                    int nextAbsPos = notes[0].position + result.phonemes[i + 1].position;
                    var (nextPhonemeUN, _) = UNoteAt(nextAbsPos);
                    if (nextPhonemeUN != null) {
                        nextVel = CalcConvel(nextPhonemeUN);
                    }
                }

                bool isManualOverride = false;
                float vel = noteVel;

                if (curUN?.phonemeExpressions != null && curUN.phonemeExpressions.Count > 0) {
                    var userExp = curUN.phonemeExpressions.FirstOrDefault(e =>
                        (e.abbr == "vel" || e.descriptor?.abbr == "vel") && e.index == i);
                    if (userExp != null) {
                        vel = userExp.value;
                        isManualOverride = true;
                    }
                }

                if (!isManualOverride) {
                    string type = Classify(phoneme.phoneme);
                    if (IsTransition(type)) {
                        var n = GetNoteForPhoneme(phoneme, notes);
                        vel = n.lyric.StartsWith("+") ? noteVel : (prevVel ?? noteVel);
                    } else if (type == "onsetCC" || type == "-CC") {
                        vel = nextVel ?? noteVel;
                    } else {
                        vel = noteVel;
                    }
                }

                phoneme.expressions = new List<PhonemeExpression> {
                    new PhonemeExpression { abbr = "vel", value = vel }
                };
                result.phonemes[i] = phoneme;
                prevVel = vel;
            }

            return result;
        }

        protected override void SyncAttributes(Note[] notes, List<string> phonemeSymbols, int startIndex, List<PhonemeAttributes> attrList) {
            syllOfIndex = new int[phonemeSymbols.Count];
            int bases = 0;
            for (int i = 0; i < phonemeSymbols.Count; i++) {
                syllOfIndex[i] = bases;
                if (IsBaseAlias(phonemeSymbols[i])) bases++;
            }
            base.SyncAttributes(notes, phonemeSymbols, startIndex, attrList);
        }

        protected override PhonemeAttributes GetDynamicPhonemeAttributes(string alias, int index, PhonemeAttributes currentAttr, Note[] notes) {
            if (unotes.Count == 0 || !useConvel) return currentAttr;

            if (currentAttr.consonantStretchRatio.HasValue &&
                Math.Abs(currentAttr.consonantStretchRatio.Value - 1.0) > 0.0001) {
                return currentAttr;
            }

            int j = index >= 0 && index < syllOfIndex.Length ? syllOfIndex[index] : 0;
            if (IsTransition(Classify(alias))) j--;
            j = Math.Min(j, notes.Length - 1);

            UNote targetUN;
            if (j >= 0) {
                (targetUN, _) = UNoteAt(notes[j].position);
            } else {
                var (ownUN, _) = UNoteAt(notes[0].position);
                int idx = unotes.IndexOf(ownUN);
                targetUN = idx > 0 ? unotes[idx - 1] : ownUN;
            }

            float vel = CalcConvel(targetUN);
            currentAttr.consonantStretchRatio = Math.Pow(2.0, (100.0 - vel) / 100.0);
            return currentAttr;
        }

        protected override bool NoGap => false;

        protected override double GetTransitionBasicLengthMs(string alias, int tone, PhonemeAttributes attr) {
            double otoLength = GetTransitionBasicLengthMsByOto(alias, tone, attr);
            foreach (var kvp in PhonemeOverrides.OrderByDescending(kv => kv.Key.Length)) {
                if (Regex.IsMatch(alias, $@"(?<![a-zA-Z]){Regex.Escape(kvp.Key)}(?![a-zA-Z])")) {
                    return GetTransitionBasicLengthMsByConstant() * kvp.Value;
                }
            }
            return otoLength;
        }
    }
}
