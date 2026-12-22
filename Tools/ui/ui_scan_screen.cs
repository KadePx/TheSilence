using System.Linq;
var BF = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public;
var ms = (UnityEngine.MonoBehaviour)UnityEngine.Object.FindFirstObjectByType<Silence.Meta.MenuScreen>();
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
    sb.AppendLine($"[{(r == null ? "menu" : r.Faction)}/{name}] \"{sn}\" {t.font.name} {t.fontSize}: {string.Join("; ", iss)}");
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
      sb.AppendLine($"[{(r == null ? "menu" : r.Faction)}/{name}] \"{(sa.Length>30?sa.Substring(0,30):sa)}\" {a.t.font.name} {a.t.fontSize}: OVERLAPS \"{(sbb.Length>30?sbb.Substring(0,30):sbb)}\" by {ov.width:0}x{ov.height:0}"); }
  }
  System.IO.File.AppendAllText(log, sb.ToString());
  outp.Append(name + "=" + n + " ");
  return n;
};

var mode = System.IO.File.ReadAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "scanname.txt")).Trim();
if (mode == "menu") {
  var root = (UnityEngine.Transform)ms.GetType().GetField("root", BF).GetValue(ms); int own = root.childCount;
  scan("Menu");
  foreach (var m in new[] { "ShowSettings", "ShowSeed", "ShowFleetLog" }) {
    try { var mi = ms.GetType().GetMethod(m, BF, null, System.Type.EmptyTypes, null); mi.Invoke(ms, null); scan(m); } catch (System.Exception e) { outp.Append(m + "=ERR(" + (e.InnerException ?? e).Message + ") "); }
  }
  // the Fleet Log with nothing met, then with everything met and destroyed, and every commander's dossier both ways
  // (the pages above are closed and the menu hidden, so only the log is looked at)
  while (root.childCount > own) UnityEngine.Object.DestroyImmediate(root.GetChild(root.childCount - 1).gameObject);
  var under = Enumerable.Range(0, own).Select(i => root.GetChild(i).gameObject).Where(x => x.activeSelf).ToList(); foreach (var x in under) x.SetActive(false);
  var p = Silence.Meta.Game.Profile;
  System.Action shut = () => { foreach (var t in UnityEngine.Object.FindObjectsByType<UnityEngine.RectTransform>(UnityEngine.FindObjectsSortMode.None)) if (t != null && (t.name == "LogShade" || t.name == "DossierShade")) UnityEngine.Object.DestroyImmediate(t.gameObject); };
  var kept = (p.Seen, p.NewInLog, p.Destroyed); // put back below: this only looks
  try {
    foreach (int kills in new[] { 0, 12 }) {
      p.NewInLog = new System.Collections.Generic.List<string>();
      p.Seen = kills == 0 ? new System.Collections.Generic.List<string>() : Silence.Core.Run.FleetLog.Entries.Select(e => e.Art).ToList();
      p.Destroyed = kills == 0 ? new System.Collections.Generic.List<Silence.Core.Run.ShipTally>() : p.Seen.Select(a => new Silence.Core.Run.ShipTally { Art = a, Count = kills }).ToList();
      foreach (var f in new[] { "Ascendancy", "Concord", "Chorus" }) { shut(); Silence.Meta.FleetLogScreen.Show(root, f); scan("FleetLog" + f + kills); }
      foreach (var e in Silence.Core.Run.FleetLog.Entries.Where(e => e.Role != "")) { shut(); typeof(Silence.Meta.FleetLogScreen).GetMethod("ShowDossier", BF).Invoke(null, new object[] { root, e, kills }); scan("Dossier_" + e.Art + kills); }
    }
  } finally { foreach (var x in under) x.SetActive(true); shut(); (p.Seen, p.NewInLog, p.Destroyed) = kept; }
} else scan(mode);
return outp.ToString();
