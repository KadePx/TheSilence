using NUnit.Framework;
using Silence.Core.Run;
using Silence.Data;

namespace Silence.Tests
{
    public class EventExitTests
    {
        [Test]
        public void EveryEventHasAChoiceAFleetWithNothingCanTake([Values("ascendancy", "concord", "chorus")] string faction)
        {
            var c = ContentLoader.Load(faction);
            foreach (var ev in c.Events)
            {
                var r = RunRules.NewRun(1, c);
                r.Scrap = 0;
                r.Ordinals = 0;
                r.Approval = 0;
                r.Darts = 0;
                r.Phase = RunPhase.Event;
                r.EventId = ev.Id;
                Assert.IsTrue(ev.Choices.Exists(ch => RunRules.CanChoose(r, ch) == null), $"{faction}: {ev.Id} has no way out for a fleet with no scrap, crew, approval or craft");
            }
        }
    }
}
