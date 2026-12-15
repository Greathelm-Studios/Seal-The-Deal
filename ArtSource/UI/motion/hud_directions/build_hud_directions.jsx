// Seal the Deal: three HUD directions as stills (2026-11-29), after Adam found v4 in game "still flat".
// Same frame and content in all three; only the treatment changes:
//   A "Tilted into the world": the v4 pieces in slight perspective, like Catalyst's projected panels.
//   B "Real objects": fewer boxes; paper is paper (angled, shadowed), numbers are lit with no panel behind.
//   C "Bold graphic cuts": slanted colour blocks and oversized type (Persona / Wipeout energy, the bible's palette).
// Colours are UiTokens; stamps are the game's baked sprites (Assets/_Project/UI/Stamps, 2x).
// Run: ~/.local/bin/effectcraft-cli script ArtSource/UI/motion/hud_directions/build_hud_directions.jsx

var REPO = "/Users/adamf/Documents/GitHub/Seal-The-Deal/";
var ROOT = REPO + "ArtSource/UI/motion/hud_directions/";
var PLATE = REPO + "ArtSource/UI/motion/hud_v3/plates/plate_01b_match_running_1080p.png";
var STAMPS = REPO + "Assets/_Project/UI/Stamps/";
var W = 1920, H = 1080, FPS = 30, DUR = 1, M = 48;

function hex(h) { return [((h >> 16) & 255) / 255, ((h >> 8) & 255) / 255, (h & 255) / 255]; }
var COBALT = hex(0x244FB9), ELECTRIC = hex(0x2879EF), CYAN = hex(0x20D4E6), PAPER = hex(0xF3F4F4), NAVY = hex(0x111B38),
    AMBER = hex(0xFF9E1B), INK2 = hex(0x434B61), INK3 = hex(0x596074), HAIR = hex(0xBDC0C7), SILVER = hex(0xC9CED3), WHITE = [1, 1, 1];
var SAIRA = ["Saira", "Expanded Light"], ARCH = ["Archivo", "SemiExpanded Medium"], ARCH_R = ["Archivo", "SemiExpanded"];

function TR(l) { return l.property("Transform"); }
function P(l) { return TR(l).property("Position"); }
function O(l) { return TR(l).property("Opacity"); }
function R(l) { return TR(l).property("Rotation"); }
function S(l) { return TR(l).property("Scale"); }

var foot = {};
function image(c, path, name) {
    if (!foot[path]) foot[path] = app.project.importFile(new ImportOptions(new File(path)));
    var l = c.layers.add(foot[path]); l.name = name; return l;
}
function box(c, name, col, x, y, w, h) {
    var l = c.layers.addSolid(col, name, w, h, 1);
    TR(l).property("Anchor Point").setValue([0, 0]); P(l).setValue([x, y]);
    return l;
}
function blurred(l, amount) { l.property("Effects").addProperty("ADBE Gaussian Blur 2").property("Blurriness").setValue(amount); return l; }
// A soft drop shadow for a w x h shape at (x, y): a blurred navy box, offset down.
function shadow(c, x, y, w, h, alpha, dy, blur) { var s = box(c, "shadow", NAVY, x + 2, y + (dy || 6), w, h); O(s).setValue(alpha || 26); return blurred(s, blur || 14); }
function poly(l, pts) {
    var m = l.property("Masks").addProperty("Mask"), s = new Shape();
    s.vertices = pts; s.closed = true; m.property("Mask Path").setValue(s); return l;
}
function txt(c, name, s, face, size, col, x, y, just, tracking) {
    var l = c.layers.addText(s); l.name = name;
    var d = l.property("Source Text").value;
    d.font = face[0]; d.fontStyle = face[1]; d.fontSize = size; d.fillColor = col;
    if (tracking) d.tracking = tracking;
    d.justification = just === "right" ? ParagraphJustification.RIGHT_JUSTIFY
        : just === "center" ? ParagraphJustification.CENTER_JUSTIFY : ParagraphJustification.LEFT_JUSTIFY;
    l.property("Source Text").setValue(d); P(l).setValue([x, y]);
    return l;
}
function digits(c, s, size, x, y, just, col) {
    var g = txt(c, "glow", s, SAIRA, size, col || ELECTRIC, x, y, just);
    blurred(g, size * 0.22); O(g).setValue(85);
    return txt(c, "digits", s, SAIRA, size, col || ELECTRIC, x, y, just);
}
function stampImage(c, word, cx, cy, scale, angle) {
    var l = image(c, STAMPS + "Stamp_" + word + ".png", "Stamp " + word);
    P(l).setValue([cx, cy]); S(l).setValue([scale, scale]); R(l).setValue(angle); O(l).setValue(92);
    return l;
}
function crosshair(c) {
    var arms = [[22, 2], [2, 22]];
    for (var i = 0; i < 2; i++) {
        box(c, "keyline", NAVY, 960 - (arms[i][0] + 2) / 2, 540 - (arms[i][1] + 2) / 2, arms[i][0] + 2, arms[i][1] + 2);
        box(c, "cross", PAPER, 960 - arms[i][0] / 2, 540 - arms[i][1] / 2, arms[i][0], arms[i][1]);
    }
}
function base(name) {
    var c = app.project.items.addComp(name, W, H, 1, DUR, FPS);
    image(c, PLATE, "Plate");
    return c;
}

// The v4 pieces as flat comps, for A to place in perspective.
function part(name, w, h) { return app.project.items.addComp(name, w, h, 1, DUR, FPS); }
function v4Lift() {
    var c = part("v4 lift", 600, 130);
    shadow(c, 0, 0, 568, 112);
    box(c, "panel", NAVY, 0, 0, 128, 112); box(c, "light", CYAN, 108, 12, 8, 8);
    digits(c, "4", 76, 64, 82, "center");
    var of = txt(c, "of", "OF 10", ARCH, 14, ELECTRIC, 64, 102, "center", 60); O(of).setValue(75);
    box(c, "slip", PAPER, 128, 22, 440, 68); box(c, "edge", COBALT, 128, 22, 4, 68);
    txt(c, "firm", "Ashcombe & Pryce", ARCH, 13, COBALT, 150, 46);
    txt(c, "goal", "Find the lift and get your firm aboard", ARCH, 21, NAVY, 150, 74);
    return c;
}
function v4Badge() {
    var c = part("v4 badge", 340, 140);
    shadow(c, 0, 14, 304, 104);
    box(c, "clip", SILVER, 130, 4, 44, 14);
    box(c, "badge", PAPER, 0, 14, 304, 104); box(c, "photo", COBALT, 14, 28, 58, 70);
    txt(c, "initial", "A", SAIRA, 38, PAPER, 43, 78, "center");
    txt(c, "firm", "Ashcombe & Pryce", ARCH, 12, COBALT, 86, 44);
    txt(c, "name", "Adam", ARCH, 22, NAVY, 86, 72); txt(c, "role", "Associate", ARCH_R, 14, INK3, 86, 92);
    box(c, "track", HAIR, 86, 102, 202, 6); box(c, "fill", COBALT, 86, 102, 125, 6);
    return c;
}
function v4Gun() {
    var c = part("v4 gun", 250, 120);
    shadow(c, 0, 0, 232, 104);
    box(c, "panel", NAVY, 0, 0, 232, 104); box(c, "light", CYAN, 212, 12, 8, 8);
    var n = txt(c, "name", "PISTOL", ARCH, 13, ELECTRIC, 20, 28, "left", 60); O(n).setValue(75);
    digits(c, "09", 62, 20, 86, "left");
    var m = txt(c, "mag", "/ 12", ARCH_R, 18, ELECTRIC, 212, 86, "right"); O(m).setValue(75);
    return c;
}
function v4Memo() {
    var c = part("v4 memo", 560, 220);
    shadow(c, 0, 0, 520, 176, 24, 10, 18);
    box(c, "sheet", PAPER, 0, 0, 520, 176); box(c, "head", COBALT, 0, 0, 520, 10);
    txt(c, "firm", "Ashcombe & Pryce", ARCH, 15, COBALT, 28, 44); txt(c, "kind", "Memo", ARCH_R, 15, INK3, 492, 44, "right");
    box(c, "rule", HAIR, 28, 58, 464, 1);
    txt(c, "title", "Briefcase secured.", ARCH, 28, NAVY, 28, 104);
    txt(c, "line", "Halloran Voss will want it back.", ARCH_R, 19, INK2, 28, 140);
    stampImage(c, "ACQUIRED", 420, 150, 46, -8);
    return c;
}

// A: the same pieces, each turned a little toward the centre of the view, as if projected on a curved visor.
function directionA() {
    var c = base("A tilted");
    crosshair(c);
    var cam = c.layers.addCamera("Camera", [960, 540]);
    var lift = c.layers.add(v4Lift()), badge = c.layers.add(v4Badge()), gun = c.layers.add(v4Gun()), memo = c.layers.add(v4Memo());
    var placed = [[lift, [360, 120, 0], 0, 24, 0], [badge, [230, 960, 0], 0, 22, -2], [gun, [1750, 960, 0], 0, -24, 2], [memo, [1010, 250, 60], 10, -6, -2]];
    for (var i = 0; i < placed.length; i++) {
        var l = placed[i][0]; l.threeDLayer = true;
        P(l).setValue(placed[i][1]);
        TR(l).property("X Rotation").setValue(placed[i][2]);
        TR(l).property("Y Rotation").setValue(placed[i][3]);
        TR(l).property("Z Rotation").setValue(placed[i][4]);
    }
    return c;
}

// B: paper is paper, numbers are lit, almost no boxes.
function directionB() {
    var c = base("B objects");
    crosshair(c);
    // Floor: a lit numeral on a soft pool of shade, no panel.
    var pool = box(c, "pool", NAVY, M - 40, M - 40, 300, 200); O(pool).setValue(62); blurred(pool, 40);
    digits(c, "4", 124, M + 4, M + 116, "left");
    var fl = txt(c, "floor", "FLOOR", ARCH, 13, ELECTRIC, M + 104, M + 74, "left", 120); O(fl).setValue(80);
    var of = txt(c, "of", "OF 10", ARCH, 18, ELECTRIC, M + 104, M + 100, "left", 60);
    // Goal: a torn-off slip taped at an angle under it.
    var slip = c.layers.add((function () {
        var p = part("slip", 470, 110);
        shadow(p, 10, 16, 430, 62, 26, 8, 10);
        box(p, "slip", PAPER, 10, 16, 430, 62);
        txt(p, "goal", "Find the lift and get your firm aboard", ARCH, 20, NAVY, 30, 54);
        var tape = box(p, "tape", SILVER, 190, 6, 70, 22); O(tape).setValue(70);
        return p;
    })());
    P(slip).setValue([M + 230, M + 190]); R(slip).setValue(-2.5);
    // Badge: hanging into the bottom-left corner, cut by the screen edge, on its lanyard.
    var b = c.layers.add(v4Badge());
    P(b).setValue([200, 1030]); R(b).setValue(7);
    // Ammo: lit digits straight on the scene with a shade pool, no panel.
    var pool2 = box(c, "pool", NAVY, W - M - 300, H - M - 170, 330, 200); O(pool2).setValue(62); blurred(pool2, 40);
    digits(c, "09", 96, W - M - 90, H - M - 10, "right");
    var mag = txt(c, "mag", "/ 12", ARCH_R, 22, ELECTRIC, W - M - 4, H - M - 14, "right");
    var gn = txt(c, "gun", "PISTOL", ARCH, 13, ELECTRIC, W - M - 90, H - M - 108, "right", 120); O(gn).setValue(75);
    // Memo: a real sheet held up at an angle, with a soft shadow.
    var memo = c.layers.add(v4Memo());
    P(memo).setValue([1020, 330]); R(memo).setValue(-4);
    return c;
}

// C: slanted colour blocks, oversized type.
function directionC() {
    var c = base("C graphic");
    crosshair(c);
    var slant = 40;
    // Floor: a cobalt slab cut on the slant with a huge numeral, the goal on a navy strip below.
    var slab = box(c, "floor slab", COBALT, 0, 30, 360, 150);
    poly(slab, [[0, 0], [360, 0], [360 - slant, 150], [0, 150]]);
    var big = txt(c, "floor", "04", SAIRA, 132, WHITE, M, 168, "left");
    var of = txt(c, "of", "/10", SAIRA, 34, WHITE, 236, 166, "left"); O(of).setValue(70);
    var strip = box(c, "goal strip", NAVY, 0, 190, 560, 48);
    poly(strip, [[0, 0], [560, 0], [560 - 14, 48], [0, 48]]);
    txt(c, "goal", "FIND THE LIFT AND GET YOUR FIRM ABOARD", ARCH, 17, WHITE, M, 221, "left", 60);
    var tick = box(c, "cyan cut", CYAN, 360 - slant + 6, 30, 6, 150); poly(tick, [[slant, 0], [slant + 6, 0], [6, 150], [0, 150]]);
    P(tick).setValue([360 - slant + 4 - slant + 40, 30]);
    // Ammo: a navy slab cut the other way, huge lit numerals.
    var gs = box(c, "gun slab", NAVY, W - 380, H - 190, 380, 160);
    poly(gs, [[slant, 0], [380, 0], [380, 160], [0, 160]]);
    digits(c, "09", 120, W - 150, H - 58, "right");
    txt(c, "mag", "/12", SAIRA, 34, ELECTRIC, W - M, H - 62, "right");
    var gn = txt(c, "gun", "PISTOL", ARCH, 14, ELECTRIC, W - 150, H - 150, "right", 120); O(gn).setValue(75);
    // Badge: a slanted card, the photo block cut to match.
    var card = box(c, "badge", PAPER, 0, H - 150, 380, 110);
    poly(card, [[0, 0], [380, 0], [380 - 30, 110], [0, 110]]);
    var ph = box(c, "photo", COBALT, 0, H - 150, 110, 110); poly(ph, [[0, 0], [110, 0], [80, 110], [0, 110]]);
    txt(c, "initial", "A", SAIRA, 54, WHITE, 36, H - 76, "left");
    txt(c, "name", "ADAM", ARCH, 22, NAVY, 120, H - 104, "left", 80);
    txt(c, "role", "Associate, Ashcombe & Pryce", ARCH_R, 13, INK3, 120, H - 82, "left");
    box(c, "track", HAIR, 120, H - 66, 210, 10); box(c, "fill", COBALT, 120, H - 66, 130, 10);
    // Event: a full-bleed cobalt band across the upper third, tilted, the stamp landing on its end.
    var band = box(c, "band", COBALT, -60, 250, W + 120, 130);
    TR(band).property("Anchor Point").setValue([(W + 120) / 2, 65]); P(band).setValue([960, 315]); R(band).setValue(-3);
    var bt = txt(c, "band title", "BRIEFCASE SECURED", SAIRA, 58, WHITE, 960, 322, "center"); R(bt).setValue(-3);
    var bl = txt(c, "band line", "Halloran Voss will want it back.", ARCH_R, 20, WHITE, 960, 356, "center"); R(bl).setValue(-3); O(bl).setValue(85);
    var st = stampImage(c, "ACQUIRED", 1500, 270, 60, -10);
    var ink = st.property("Effects").addProperty("ADBE Fill"); ink.property("Color").setValue(WHITE);
    return c;
}

var comps = [directionA(), directionB(), directionC()];
app.project.save(new File(ROOT + "hud_directions.ecproj"));
writeLn("saved " + ROOT + "hud_directions.ecproj");
