using System;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.IO;
using System.Linq;
using Classic;
using OpenUtau.Api;
using OpenUtau.Classic;
using OpenUtau.Core.G2p;
using OpenUtau.Core.Ustx;
using Serilog;
using YamlDotNet.Core.Tokens;
using System.Text.RegularExpressions;
using OpenUtau.Core;

namespace OpenUtau.Plugin.Builtin {
    [Phonemizer("EN CVVC Sango321 Phonemizer", "EN CVVC", "Cadlaxa", language: "EN")]
    public class SangoPhonemizer : ArpasingPlusPhonemizer {
        protected override string YamlFileName => "en-cvvc-sango.yaml";
        protected override byte[] YamlTemplate => EN_CVVC_Sango321.data.Resource1.template;
        protected override string YamlVersion => "1.0";
        public SangoPhonemizer() {
            this.vowels = Array.Empty<string>();
            this.consonants = Array.Empty<string>();
            this.diphthongTails = new Dictionary<string, string>() {
                { "ay", "y" },
                { "ey", "y" },
                { "oy", "y" },
                { "uy", "y" },
                { "aw", "w" },
                { "ew", "w" },
                { "ow", "w" },
                { "iw", "w" },
            };
            /*this.dictionaryReplacements = ("aa=a;ae=ah;ah=V;ao=aw;aw=aU;ax=a;ay=aI;" +
            "b=b;ch=ch;d=d;dh=th;" + "dx=d;eh=e;er=er;ey=eI;f=f;g=g;hh=h;ih=i;iy=ii;jh=j;k=k;l=l;m=m;n=n;ng=ng;ow=oU;oy=OI;" +
            "p=p;q=-;r=r;s=s;sh=sh;t=t;th=thh;" + "uh=uu;uw=uu;v=v;w=w;" + "y=y;z=z;zh=jj").Split(';')
                .Select(entry => entry.Split('='))
                .Where(parts => parts.Length == 2)
                .Where(parts => parts[0] != parts[1])
                .ToDictionary(parts => parts[0], parts => parts[1]);*/
        }
        protected override string[] GetVowels() => vowels;
        protected override string[] GetConsonants() => consonants;
        protected override string GetDictionaryName() => "";

        protected override string? GetHardcodedFallback(string alias, int tone, HashSet<string> suppressedTokens) {
            return null;
        }

        // Endings has 50 ticks gap
        protected override bool NoGap => true;
    }
}
