using System.Linq;
var BF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public;
var ms = UnityEngine.Object.FindFirstObjectByType<Silence.Meta.MapScreen>();
var r = Silence.Meta.Game.Run; var c = Silence.Meta.Game.Content;
var RR = typeof(Silence.Core.Run.RunRules);
var outp = new System.Text.StringBuilder();
var log = "Temp/ui-scan.txt";
System.Func<string, int> scan = (name) => {
  UnityEngine.Canvas.ForceUpdateCanvases();
  var sb = new System.Text.StringBuilder(); int n = 0;
  var boxes = new System.Collections.Generic.List<(TMPro.TextMeshProUGUI t, UnityEngine.Rect g)>();
  foreach (var t in UnityEngine.Object.FindObjectsByType<TMPro.TextMeshProUGUI>(UnityEngine.FindObjectsSortMode.None)) {
    if (!t.isActiveAndEnabled || string.IsNullOrWhiteSpace(t.text) || t.color.a < 0.05f) continue;
    t.ForceMeshUpdate(); var ti = t.textInfo; if (ti.characterCount == 0) continue;
    float x0 = 1e9f, y0 = 1e9f, x1 = -1e9f, y1 = -1e9f; int vis = 0;
    for (int i = 0; i < ti.characterCount && i < t.maxVisibleCharacters; i++) { var ci = ti.characterInfo[i]; if (!ci.isVisible) continue; vis++;
      var a = t.rectTransform.TransformPoint(ci.bottomLeft); var b2 = t.rectTransform.TransformPoint(ci.topRight);
      x0 = System.Math.Min(x0, a.x); y0 = System.Math.Min(y0, a.y); x1 = System.Math.Max(x1, b2.x); y1 = System.Math.Max(y1, b2.y); }
    if (vis == 0) continue;
    // world -> layout pixels via the root canvas scale
    float k = t.canvas.rootCanvas.transform.lossyScale.x;
    var g = new UnityEngine.Rect(x0 / k, y0 / k, (x1 - x0) / k, (y1 - y0) / k);
    boxes.Add((t, g));
    string sn = t.GetParsedText().Replace("\n", " "); if (sn.Length > 48) sn = sn.Substring(0, 48);
    var iss = new System.Collections.Generic.List<string>();
    var p = t.transform.parent; UnityEngine.UI.Image fr = null;
    while (p != null) { var im = p.GetComponent<UnityEngine.UI.Image>(); if (im != null && im.enabled && im.color.a > 0.05f && (im.type == UnityEngine.UI.Image.Type.Sliced || im.GetComponent<UnityEngine.UI.Button>() != null || im.sprite != null && im.sprite.border.sqrMagnitude > 0 || im.name.StartsWith("Button") || im.name.Contains("Glass") || im.name.Contains("Plate") || im.name.Contains("Well") || im.name == "Dialog")) { fr = im; break; } p = p.parent; }
    if (fr != null) {
      var corners = new UnityEngine.Vector3[4]; fr.rectTransform.GetWorldCorners(corners);
      float gl = (x0 - corners[0].x) / k, gr = (corners[2].x - x1) / k, gb = (y0 - corners[0].y) / k, gt = (corners[2].y - y1) / k;
      float gm = System.Math.Min(System.Math.Min(gl, gr), System.Math.Min(gb, gt));
      bool btn = fr.GetComponent<UnityEngine.UI.Button>() != null;
      bool own = btn && t.transform.parent == fr.transform && t.rectTransform.anchorMax == UnityEngine.Vector2.one;
      float gx = System.Math.Min(gl, gr), gy = System.Math.Min(gb, gt);
      // a drawn plate has a frame of its own thickness: text has to clear that, not only the pane's edge
      string sp = fr.sprite != null ? fr.sprite.name : "";
      float th = sp == "d_window" ? 22f : sp == "d_panel" || sp == "d_well" ? 9f : sp == "d_key" ? 10f : sp == "d_chip" ? 7f : 0f;
      if (gx < (btn ? 12f : 8f) || gy < (btn ? 3f : 4f)) iss.Add($"{(gm < 0 ? "CROSSES" : "tight in")} {(btn ? "button" : "frame")} '{fr.name}' L{gl:0} R{gr:0} T{gt:0} B{gb:0}");
      else if (th > 0 && (gl < th + 2f || gr < th + 2f || gt < th + 1f || gb < th + 1f)) iss.Add($"ON THE METAL of {sp} '{fr.name}' (frame {th:0}) L{gl:0} R{gr:0} T{gt:0} B{gb:0}");
      if (own && ti.lineCount > 1) iss.Add($"button label on {ti.lineCount} lines");
    }
    if (iss.Count == 0) continue; n++;
    sb.AppendLine($"[{r.Faction}/{name}] \"{sn}\" {t.font.name} {t.fontSize}: {string.Join("; ", iss)}");
  }
  for (int i = 0; i < boxes.Count; i++) for (int j = i + 1; j < boxes.Count; j++) {
    var a = boxes[i]; var b = boxes[j];
    if (a.t.canvas.rootCanvas != b.t.canvas.rootCanvas) continue;
    System.Func<UnityEngine.Transform, UnityEngine.Transform> layer = (tr) => { var q = tr; UnityEngine.Transform last = tr; while (q != null) { if (q.name == "Overlay" || q.name == "Dialog") return q; last = q; q = q.parent; } return null; };
    if (layer(a.t.transform) != layer(b.t.transform)) continue;
    if (a.t.transform.IsChildOf(b.t.transform) || b.t.transform.IsChildOf(a.t.transform)) continue;
    var ov = UnityEngine.Rect.MinMaxRect(System.Math.Max(a.g.xMin, b.g.xMin), System.Math.Max(a.g.yMin, b.g.yMin), System.Math.Min(a.g.xMax, b.g.xMax), System.Math.Min(a.g.yMax, b.g.yMax));
    if (ov.width > 1 && ov.height > 1) { n++;
      string sa = a.t.GetParsedText().Replace("\n"," "), sbb = b.t.GetParsedText().Replace("\n"," ");
      sb.AppendLine($"[{r.Faction}/{name}] \"{(sa.Length>30?sa.Substring(0,30):sa)}\" {a.t.font.name} {a.t.fontSize}: OVERLAPS \"{(sbb.Length>30?sbb.Substring(0,30):sbb)}\" by {ov.width:0}x{ov.height:0}"); }
  }
  System.IO.File.AppendAllText(log, sb.ToString());
  outp.Append(name + "=" + n + " ");
  return n;
};
System.Action<string> show = (m) => {
  try { typeof(Silence.Meta.MapScreen).GetField("arrivalShown", BF).SetValue(ms, $"{r.Seed}:{r.Sector}:{r.CurrentNode}:{r.Phase}");
        var show1 = ms.GetType().GetMethod(m, BF); // a dialog with a default argument is opened with it
        show1.Invoke(ms, show1.GetParameters().Select(p => p.DefaultValue).ToArray()); scan(m); }
  catch (System.Exception e) { outp.Append(m + "=ERR(" + (e.InnerException ?? e).Message + ") "); }
};
show("ShowBriefing");
Silence.Core.Run.RunRules.DismissBriefing(r);
r.Phase = Silence.Core.Run.RunPhase.Map; show("Refresh");
show("ShowPause"); show("ShowDeck"); show("ShowFleet"); show("ShowFleetList"); show("ShowRelicChoice"); show("ShowEdictChoice"); show("ShowCouncil");
foreach (var ev in c.Events) {
  r.EventId = ev.Id; r.Phase = Silence.Core.Run.RunPhase.Event; show("ShowEvent");
  try { Silence.Core.Run.RunRules.ChooseEvent(r, c, ev.Choices.Count - 1); r.EventId = ev.Id; show("ShowEventResult"); } catch (System.Exception e) { outp.Append("result " + ev.Id + " ERR(" + e.Message + ") "); }
  r.Phase = Silence.Core.Run.RunPhase.Map;
}
RR.GetMethod("OpenShop", BF).Invoke(null, new object[] { r, c, new Silence.Core.Random.Pcg32(5UL) });
r.Phase = Silence.Core.Run.RunPhase.Shipyard; show("ShowYardItems"); show("ShowYardShips"); show("ShowYardServices");
{ var pi = r.Shop.Picks.FindIndex(x => x.Kind == "card" && Silence.Core.Run.Fleet.IsItem(x.Id)); if (pi >= 0) { try { ms.GetType().GetMethod("ShowYardPlaces", BF).Invoke(ms, new object[] { pi }); scan("ShowYardPlaces"); } catch (System.Exception e) { outp.Append("ShowYardPlaces=ERR(" + (e.InnerException ?? e).Message + ") "); } } }
show("ShowYardItems");
Silence.Meta.MapScreen.NoHailIntro = true;
r.Phase = Silence.Core.Run.RunPhase.Hail; show("ShowHail");
r.Phase = Silence.Core.Run.RunPhase.Map;
Silence.Core.Run.RunRules.Travel(r, c, Silence.Core.Run.RunRules.Choices(r)[0].Id);
show("ShowBattlePrompt");
var hull = new int[r.Ships.Count]; for (int i = 0; i < hull.Length; i++) hull[i] = r.Ships[i].Hull - 3;
try { Silence.Core.Run.RunRules.FinishBattle(r, c, new Silence.Core.Run.BattleResult { Outcome = Silence.Core.Battle.BattleOutcome.Victory, Turns = 4, Ordinals = 20, Hull = hull }); r.Reward.RelicChoices.Clear(); show("ShowReward"); } catch (System.Exception e) { outp.Append("reward ERR(" + e.Message + ") "); }
r.Phase = Silence.Core.Run.RunPhase.Over; show("ShowRunOver");
r.Phase = Silence.Core.Run.RunPhase.SectorClear; show("ShowSectorClear");
return outp.ToString();
