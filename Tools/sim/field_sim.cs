// Field vs hex bot runs (the gridless pivot): win rates, where runs end, battle length. Writes Temp/fieldsim-out.txt.
// Optional overrides in Temp/fieldsim.txt: "ascDmg ascHull seeds [field] [conDmg conHull]" (percents, seed count; "field" skips hex).
using System.Linq;
using Silence.Core.Run;
using Silence.Data;
var args = System.IO.File.Exists("Temp/fieldsim.txt") ? System.IO.File.ReadAllText("Temp/fieldsim.txt").Trim().Split(' ') : new string[0];
int seeds = args.Length > 2 ? int.Parse(args[2]) : 40;
var sb = new System.Text.StringBuilder();
foreach (bool field in (args.Length > 3 && args[3] == "field") ? new[] { true } : new[] { false, true })
foreach (var fac in ContentLoader.Factions)
{
    var c = ContentLoader.Load(fac, true);
    int o = fac == "concord" && args.Length > 5 ? 4 : 0;
    if (args.Length > 0) c.Config.FieldEnemyDamagePercent = int.Parse(args[o == 4 ? 4 : 0]);
    if (args.Length > 1) c.Config.FieldEnemyHullPercent = int.Parse(args[o == 4 ? 5 : 1]);
    int won = 0, lost = 0, outpaced = 0, battles = 0, turns = 0, sector2 = 0;
    var where = new System.Collections.Generic.Dictionary<string, int>();
    for (long seed = 1; seed <= seeds; seed++)
    {
        var r = RunBot.Play(seed, c, 500, field);
        if (r.Result == RunResult.Victory) won++; else if (r.Result == RunResult.Defeat) lost++; else outpaced++;
        if (r.Sector > 1) sector2++;
        battles += r.BattleNumber; turns += r.TurnsFought;
        if (r.Result != RunResult.Victory) { string k = r.Journal.LastOrDefault(j => j.Contains(":"))?.Split(':')[0] ?? "?"; where[k] = where.TryGetValue(k, out int n) ? n + 1 : 1; }
    }
    sb.AppendLine($"{(field ? "FIELD" : "hex  ")} {fac,-10} won {won}/{seeds} lost {lost} outpaced {outpaced} reached sector 2 {sector2}; {turns / (double)System.Math.Max(1, battles):0.0} turns a battle; lost at: {string.Join(", ", where.OrderByDescending(x => x.Value).Take(4).Select(x => x.Key + " " + x.Value))}");
}
System.IO.File.WriteAllText("Temp/fieldsim-out.txt", sb.ToString());
return sb.ToString();
