// Seal the Deal: bakes the HUD v4 ink stamps (PRIORITY and ACQUIRED in white, LET GO in red) as flat, unrotated sprites for Unity.
// The same drawing as build_hud_v4.jsx's ink stamp, at twice its on-screen size, on a transparent background.
// Unity rotates and scales them (FloorRaceMemo, CombatHud). Images can't be localised: a translation needs a new bake.
// Run: ~/.local/bin/effectcraft-cli script ArtSource/UI/motion/hud_v4/bake_stamps.jsx
//      then render-frame each comp (see docs/systems/MENU_AND_HUD.md, "Stamps").

var ROOT = "/Users/adamf/Documents/GitHub/Seal-The-Deal/ArtSource/UI/motion/hud_v4/";
function hex(h) { return [((h >> 16) & 255) / 255, ((h >> 8) & 255) / 255, (h & 255) / 255]; }
var STAMP_RED = hex(0xD0232A), WHITE = [1, 1, 1];
var STAMP = ["Saira", "ExtraBold"];
var SCALE = 2;

function TR(l) { return l.property("Transform"); }
function box(c, name, col, x, y, w, h) {
    var l = c.layers.addSolid(col, name, w, h, 1);
    TR(l).property("Anchor Point").setValue([0, 0]);
    TR(l).property("Position").setValue([x, y]);
    return l;
}
function txt(c, s, size, col, x, y) {
    var l = c.layers.addText(s);
    var d = l.property("Source Text").value;
    d.font = STAMP[0]; d.fontStyle = STAMP[1]; d.fontSize = size; d.fillColor = col; d.tracking = 40;
    d.justification = ParagraphJustification.CENTER_JUSTIFY;
    l.property("Source Text").setValue(d);
    TR(l).property("Position").setValue([x, y]);
    return l;
}

function bake(name, word, size, col) {
    size *= SCALE;
    var w = Math.round(word.length * size * 0.72 + size * 1.1), h = Math.round(size * 1.45), k = Math.max(4, Math.round(size / 9));
    var pad = 24 * SCALE, sw = w + pad * 2, sh = h + pad * 2;
    var art = app.project.items.addComp(name + " art", sw, sh, 1, 1, 30);
    var rules = [[pad, pad, w, k], [pad, pad + h - k, w, k], [pad, pad, k, h], [pad + w - k, pad, k, h]];
    for (var i = 0; i < rules.length; i++) box(art, "rule " + i, col, rules[i][0], rules[i][1], rules[i][2], rules[i][3]);
    txt(art, word, size, col, sw / 2, sh / 2 + size * 0.36);

    var c = app.project.items.addComp(name, sw, sh, 1, 1, 30);
    var l = c.layers.add(art);
    var fx = l.property("Effects");
    var rough = fx.addProperty("ADBE Roughen Edges");
    rough.property("Border").setValue(Math.max(1.5 * SCALE, size * 0.05));
    rough.property("Edge Sharpness").setValue(1.6);
    rough.property("Scale").setValue(55 * SCALE);
    var wob = fx.addProperty("ADBE Turbulent Displace");
    wob.property("Amount").setValue(2.5 * SCALE);
    wob.property("Size").setValue(14 * SCALE);
    writeLn(name + " " + sw + "x" + sh);
}

bake("Stamp_LET_GO", "LET GO", 46, STAMP_RED);
// White: these sit on the cobalt event band.
bake("Stamp_PRIORITY_WHITE", "PRIORITY", 26, WHITE);
bake("Stamp_ACQUIRED_WHITE", "ACQUIRED", 26, WHITE);
app.project.save(new File(ROOT + "stamps.ecproj"));
writeLn("saved " + ROOT + "stamps.ecproj");
