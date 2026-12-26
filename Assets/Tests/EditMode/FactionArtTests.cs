using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Silence.Core.Open;
using Silence.Data;

namespace Silence.Tests
{
    /// <summary>The faction-specific interface falls back quietly when art is missing, so a gap has to be found here.</summary>
    public class FactionArtTests
    {
        static void Has(string sprite) =>
            Assert.IsNotNull(ArtLibrary.Instance.Sprite(sprite), $"no {sprite}: run Tools/draw_faction_ui.py, then Silence > Rebuild Art Library");

        [Test]
        public void EveryEdictHasAPictureAndTheHuntHasOneForEachCommander()
        {
            var content = ContentLoader.Load("ascendancy");
            Assert.IsNotEmpty(content.Edicts);
            foreach (var e in content.Edicts.Where(e => e.Kind != "kill_commander")) Has("edict_" + e.Id);
            foreach (var n in content.Nemeses) Has(n.Portrait.Replace("portrait_", "edict_the_hunt_"));
            foreach (var state in new[] { "", "_broken", "_kept" })
            {
                Has("seal_edict" + state);
                Has("seal_edict" + state + "_s");
            }
        }

        [Test]
        public void EveryFleetHasItsInsigniaAndTheLogItsFrames()
        {
            foreach (string fleet in new[] { "asc", "con", "cho" })
                for (int rank = 2; rank <= Silence.Core.Run.Veterancy.MaxRank; rank++) Has($"insignia_{fleet}_{rank}");
            Has("log_frame_gilded");
            Has("log_frame_banner");
        }

        [Test]
        public void EveryOfficerHasAPhotographInBothSizes()
        {
            var content = ContentLoader.Load("concord");
            Assert.IsNotEmpty(content.Officers);
            foreach (var o in content.Officers)
            {
                Has("officer_" + o.Id);
                Has("officer_" + o.Id + "_l");
            }
            foreach (var lamp in new[] { "off", "amber", "blue", "red" }) Has("lamp_" + lamp);
        }

        [Test]
        public void EveryFleetHasItsOwnFramesAndControls([Values("asc", "con", "cho")] string look)
        {
            foreach (var plate in new[] { "window", "panel", "well", "key", "chip" })
            {
                Has($"ui2_{plate}_{look}");
                // cut by the same borders as the plain kit, so it has to be the same size
                Assert.AreEqual(ArtLibrary.Instance.Sprite("ui2_" + plate).rect.size, ArtLibrary.Instance.Sprite($"ui2_{plate}_{look}").rect.size, plate);
            }
            foreach (var sound in new[] { "sfx_click", "sfx_ui_hover_a", "sfx_ui_hover_b" })
                Assert.IsNotNull(ArtLibrary.Instance.Clip(sound + "_" + look), $"no {sound}_{look}: run Tools/make_sfx.py");
        }

        [Test]
        public void EveryFleetHasAYardWithBerthsAndItsOwnStamps([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var content = ContentLoader.Load(faction);
            Has(content.Faction.YardArt);
            foreach (var part in new[] { "berth_", "arm_" })
                Assert.IsNotNull(ArtLibrary.Instance.Sprite(part + faction.Substring(0, 3)), $"no {part}{faction.Substring(0, 3)}: run Tools/draw_yard.py");
            foreach (var word in new[] { content.Faction.YardSold, content.Faction.YardMended })
            {
                Assert.IsNotEmpty(word);
                Assert.IsNotNull(ArtLibrary.Instance.Sprite("stamp_" + word.ToLowerInvariant()), $"no stamp for {word}: run Tools/draw_yard.py");
            }
            foreach (var sound in new[] { "sfx_yard_work", "sfx_yard_dock", "sfx_yard_stamp" })
                Assert.IsNotNull(ArtLibrary.Instance.Clip(faction == "chorus" ? sound + "_cho" : sound), $"no {sound} for {faction}: run Tools/make_sfx.py");
        }

        [Test]
        public void TheChorusGrowsAndHealsWhereOthersSellAndRepair()
        {
            Assert.AreEqual(("Sold", "Repaired"), Words("ascendancy"));
            Assert.AreEqual(("Sold", "Repaired"), Words("concord"));
            Assert.AreEqual(("Grown", "Healed"), Words("chorus"));

            static (string, string) Words(string faction)
            {
                var f = ContentLoader.Load(faction).Faction;
                return (f.YardSold, f.YardMended);
            }
        }

        /// <summary>Two weapons with one icon cannot be told apart in the hold, and one with none is an empty tile.</summary>
        [Test]
        public void EveryArsenalWeaponAndSystemHasAnIconOfItsOwn()
        {
            foreach (string id in Arsenal.Ids)
            {
                Assert.AreEqual(id, Arsenal.Ability(id).Art, $"{id} borrows another's icon");
                Assert.IsNotNull(ArtLibrary.Instance.Sprite("card_" + id), $"no card_{id}: add it, then Silence > Rebuild Art Library");
            }
        }

        [Test]
        public void EveryEventHasAPictureNoOtherEventOfThatFleetUses([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var used = new HashSet<string>();
            foreach (var e in ContentLoader.Load(faction).Events)
            {
                Assert.IsNotNull(ArtLibrary.Instance.Sprite(e.Art), $"{faction}, {e.Title}: no picture {e.Art}");
                Assert.IsTrue(used.Add(e.Art), $"{faction}, {e.Title}: {e.Art} is another event's picture");
            }
        }

        /// <summary>A yard sells hulls and shows each one in a berth: a ship with no picture would leave its berth empty.</summary>
        [Test]
        public void EveryHullAFleetCanHaveHasAPictureForItsBerth([Values("ascendancy", "concord", "chorus")] string faction)
        {
            foreach (var hull in ContentLoader.Load(faction).Hulls)
                Assert.IsNotNull(ArtLibrary.Instance.Sprite("iso_" + Silence.Core.Run.FieldBattle.HullArt(hull) + "_east"), $"{faction}: no picture of {hull.Name}");
        }
    }
}
