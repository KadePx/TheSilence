using System;
using System.Linq;
using Silence.Core.Run;

namespace Silence.Data
{
    /// <summary>What is known about the commander of a ship in the Fleet Log.</summary>
    public sealed class Dossier
    {
        public string Name = "", Title = "", Portrait = "", Trait = "", Tactic = "", Quote = "", LastWords = "", Epitaph = "";
        /// <summary>The relic taken from the wreck; null when there is none.</summary>
        public RelicDef Trophy;
    }

    /// <summary>
    /// The commanders' dossiers, read from the same content their fights are: a rival's from whichever run hunts with
    /// them, a gate boss's from the fight for the gate.
    /// </summary>
    public static class Dossiers
    {
        /// <summary>The dossier for a commander's own ship (its log key), or null for any other ship.</summary>
        public static Dossier For(string art)
        {
            string role = FleetLog.Entry(art)?.Role;
            if (string.IsNullOrEmpty(role)) return null;
            foreach (string faction in ContentLoader.Factions)
            {
                var content = ContentLoader.Load(faction);
                var rival = content.Nemeses.Find(n => FieldBattle.UnitArt(n.Ship) == art);
                if (rival != null)
                    return new Dossier
                    {
                        Name = rival.Name, Title = rival.Title, Portrait = rival.Portrait, Trait = rival.Trait, Tactic = rival.Tactic,
                        Quote = rival.HailFirst, LastWords = rival.BarkDeath, Epitaph = rival.Epitaph,
                        Trophy = content.Relics.Find(r => r.Id == rival.Trophy),
                    };
                var gate = content.Encounters.Find(e => e.Tier == 3 && e.Units.Any(u => FieldBattle.UnitArt(u.Unit) == art));
                if (gate == null) continue;
                // "Archon Thale, the Hand of the Prime"
                int comma = gate.Speaker.IndexOf(", ", StringComparison.Ordinal);
                string title = comma < 0 ? gate.Name : gate.Speaker.Substring(comma + 2);
                return new Dossier
                {
                    Name = comma < 0 ? gate.Speaker : gate.Speaker.Substring(0, comma), Title = char.ToUpperInvariant(title[0]) + title.Substring(1),
                    Portrait = "portrait_" + gate.Id, Tactic = gate.Intro, Quote = gate.Taunt,
                };
            }
            return null;
        }
    }
}
