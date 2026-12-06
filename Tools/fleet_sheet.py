from PIL import Image, ImageDraw, ImageFont
import sys
root = "C:/Users/Kade/TheSilence/"
hc, iso = root + "ArtSource/HullConcepts/", root + "Assets/_Project/Art/Ships/IsoDemo/"
fonts = root + "Assets/_Project/Fonts/Pixel/"
H = ImageFont.truetype(fonts + "SilenceHeading.ttf", 32)
B = ImageFont.truetype(fonts + "SilenceBody.ttf", 16)
L = ImageFont.truetype(fonts + "SilenceLabel.ttf", 12)
# (picture, name, class, status)  status: "in game" = field art now, "picture" = one picture only, "new" = made today
rows = [
 ("THE ASCENDANCY", (236, 228, 210), [
  (iso + "iso_asc_battleship_east.png", "Ninth Sentence", "Battleship", "in game"),
  (iso + "iso_asc_cruiser_east.png", "Sentence", "Cruiser", "in game"),
  (iso + "iso_asc_blade_east.png", "Blade", "Escort", "in game"),
  (iso + "iso_asc_escort_east.png", "Needle", "Escort", "in game"),
  (hc + "asc_concept_0.png", "Edict", "Cruiser", "picture"),
  (hc + "asc_concept_2.png", "Waymind", "Cruiser", "picture"),
  (hc + "asc_concept_1.png", "Reliquary", "Carrier", "picture"),
  (hc + "asc_concept_7.png", "Creche", "Carrier", "picture"),
  (hc + "asc_concept_3.png", "Mandate", "Destroyer", "picture"),
  (hc + "asc_concept_6.png", "Interdict", "Destroyer", "picture"),
  (hc + "asc_concept_4.png", "Writ", "Frigate", "picture"),
  (hc + "asc_concept_5.png", "Censure", "Frigate", "picture")]),
 ("THE CONCORD", (214, 170, 100), [
  (hc + "con_redraw_long_promise.png", "Long Promise", "Carrier", "redrawn"),
  (hc + "con_redraw_line_frigate.png", "Line frigate", "Frigate", "redrawn"),
  (hc + "con_redraw_outrider.png", "Outrider", "Frigate", "redrawn"),
  (hc + "con_redraw_skiff.png", "Skiff", "Escort", "redrawn"),
  (hc + "con_concept_4.png", "Council Ark", "Battleship", "picture"),
  (hc + "con_concept_0.png", "Common Cause", "Cruiser", "picture"),
  (hc + "con_concept_1.png", "Quorum", "Cruiser", "picture"),
  (hc + "con_concept_2.png", "Free Trader", "Cruiser", "picture"),
  (hc + "con_concept_3.png", "Harpooner", "Destroyer", "picture"),
  (hc + "con_concept_7.png", "Tidewall", "Destroyer", "picture"),
  (hc + "con_concept_5.png", "Lantern", "Frigate", "picture"),
  (hc + "con_concept_6.png", "Mason", "Frigate", "picture")]),
 ("THE CHORUS", (176, 140, 230), [
  (hc + "cho_ship_requiem.png", "Requiem", "Battleship", "redrawn"),
  (hc + "cho_ship_first_cantor.png", "First Cantor", "Cruiser", "redrawn"),
  (hc + "cho_ship_canticle.png", "Canticle Cantor", "Cruiser", "redrawn"),
  (hc + "cho_ship_dirge.png", "Dirge Cantor", "Cruiser", "redrawn"),
  (hc + "cho_ship_brood_cantor.png", "Brood Cantor", "Carrier", "redrawn"),
  (hc + "cho_ship_fugue.png", "Fugue", "Destroyer", "redrawn"),
  (hc + "cho_ship_chorister.png", "Chorister", "Frigate", "redrawn"),
  (hc + "cho_ship_descant.png", "Descant", "Escort", "redrawn")]),
]
CW, CH, PAD, TOP = 300, 330, 16, 90
cols = max(len(r[2]) for r in rows)
W = PAD + cols * CW
Ht = TOP + sum(60 + CH for _ in rows) + PAD
img = Image.new("RGB", (W, Ht), (11, 14, 20))
d = ImageDraw.Draw(img)
d.text((PAD + 8, 24), "THE SILENCE - EXAMPLE FLEET", font=H, fill=(236, 240, 245))
d.text((PAD + 760, 38), "Cyan: field art in the game now.   Brass: one picture.   Green: redrawn today (the Chorus as built ships).", font=B, fill=(150, 160, 175))
status_col = {"in game": (90, 220, 255), "picture": (201, 162, 74), "new": (120, 220, 120), "redrawn": (120, 220, 120)}
y = TOP
for title, col, ships in rows:
    d.text((PAD + 8, y + 18), title, font=H, fill=col)
    y += 60
    for i, (p, name, cls, st) in enumerate(ships):
        x = PAD + i * CW
        d.rectangle([x + 4, y, x + CW - 8, y + CH - 12], outline=(30, 60, 80), fill=(16, 22, 30))
        s = Image.open(p).convert("RGBA")
        bb = s.getbbox()
        if bb: s = s.crop(bb)
        k = 2 if 'HullConcepts' in p else max(1, min(4, (CW - 40) // s.width, 230 // s.height))
        s = s.resize((s.width * k, s.height * k), Image.NEAREST)
        img.paste(s, (x + (CW - 4 - s.width) // 2, y + 12 + (230 - s.height) // 2), s)
        d.text((x + 16, y + 252), name.upper(), font=B, fill=(236, 240, 245))
        d.text((x + 16, y + 276), cls.upper(), font=L, fill=(150, 160, 175))
        d.text((x + 16, y + 294), st.upper(), font=L, fill=status_col[st])
    y += CH
out = root + "ArtSource/HullConcepts/example_fleet.png"
img.save(out)
print(out, img.size)
