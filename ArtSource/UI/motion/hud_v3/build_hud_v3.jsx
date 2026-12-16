// Seal the Deal: in-game HUD v3 motion mockup (2026-11-28), Mirror's Edge Catalyst direction in the game's own palette.
// Reference: ArtSource/References/mirrors_edge/catalyst_ui (solid accent slabs, wide light caps, an almost empty HUD).
// Cobalt replaces Catalyst's red; the rival stays amber; colours are UiTokens. Saira Expanded Light is the Unity kit's face.
// Plates: plates/*.png, the game with no HUD (ShootingLaneSetup HUD capture, FloorRace.unity, 2026-11-28).
// Motion: entrances ease-out <= 260 ms, exits ease-in 180 ms, stagger <= 40 ms, one focal point at a time.
// Reduced motion: every slide and wipe becomes an opacity change of the same duration.
// Run: ~/.local/bin/effectcraft-cli script ArtSource/UI/motion/hud_v3/build_hud_v3.jsx  -> hud_v3.ecproj
// (call the CLI by its full path: a bare `script` is macOS's terminal recorder)

var ROOT = "/Users/adamf/Documents/GitHub/Seal-The-Deal/ArtSource/UI/motion/hud_v3/";
var SFX = "/Users/adamf/Documents/GitHub/Seal-The-Deal/Assets/_Project/Audio/UI/";
var FPS = 60, DUR = 15.0, W = 1920, H = 1080, M = 48;

function hex(h) { return [((h >> 16) & 255) / 255, ((h >> 8) & 255) / 255, (h & 255) / 255]; }
var COBALT = hex(0x244FB9), PAPER = hex(0xF3F4F4), NAVY = hex(0x111B38), AMBER = hex(0xFF9E1B), BLACK = hex(0x101116);
var SAIRA = ["Saira", "Expanded Light"], ARCH = ["Archivo", "SemiExpanded Medium"], ARCH_R = ["Archivo", "SemiExpanded"];

// Beats (seconds).
var BOOT = 0.4, BRIEF = 1.4, BRIEF_OUT = 3.2, PIN = 3.6, TAKEN = 6.2, TAKEN_OUT = 7.9;
var SHOTS = [8.4, 8.7, 9.0], HIT = 8.75, HURT = 9.8, SETTLE = 11.0, DOWN = 11.8;

function outQuart(u) { return 1 - Math.pow(1 - u, 4); }
function inCubic(u) { return u * u * u; }
function lin(u) { return u; }
function lerp(a, b, e) {
    if (a instanceof Array) { var r = []; for (var i = 0; i < a.length; i++) r.push(a[i] + (b[i] - a[i]) * e); return r; }
    return a + (b - a) * e;
}
// Bakes one eased move as a key per frame, so every curve is exact whatever the host's own easing does.
function anim(prop, t0, t1, v0, v1, ease) {
    var f0 = Math.round(t0 * FPS), f1 = Math.round(t1 * FPS);
    for (var f = f0; f <= f1; f++) prop.setValueAtTime(f / FPS, lerp(v0, v1, (ease || outQuart)(f1 === f0 ? 1 : (f - f0) / (f1 - f0))));
}
function hold(prop, t, v) { prop.setValueAtTime(t, v); }
// Switches a value on at t with no ramp from the previous key.
function step(prop, t, v0, v1) { prop.setValueAtTime(t - 1 / FPS, v0); prop.setValueAtTime(t, v1); }
function TR(l) { return l.property("Transform"); }
function P(l) { return TR(l).property("Position"); }
function O(l) { return TR(l).property("Opacity"); }
function S(l) { return TR(l).property("Scale"); }
function R(l) { return TR(l).property("Rotation"); }

var plates = {};
function plate(c, name, t0, t1) {
    if (!plates[name]) plates[name] = app.project.importFile(new ImportOptions(new File(ROOT + "plates/plate_" + name + "_1080p.png")));
    var l = c.layers.add(plates[name]);
    l.name = "Plate " + name;
    l.inPoint = t0; l.outPoint = t1;
    return l;
}

// A slab whose anchor sits on its left (or right) edge, so a horizontal scale reads as a wipe.
function slab(c, name, col, x, y, w, h, fromRight) {
    var l = c.layers.addSolid(col, name, w, h, 1);
    TR(l).property("Anchor Point").setValue([fromRight ? w : 0, h / 2]);
    P(l).setValue([fromRight ? x + w : x, y + h / 2]);
    return l;
}
function txt(c, name, s, face, size, col, x, y, just) {
    var l = c.layers.addText(s);
    l.name = name;
    var d = l.property("Source Text").value;
    d.font = face[0]; d.fontStyle = face[1]; d.fontSize = size; d.fillColor = col;
    d.justification = just === "right" ? ParagraphJustification.RIGHT_JUSTIFY
        : just === "center" ? ParagraphJustification.CENTER_JUSTIFY : ParagraphJustification.LEFT_JUSTIFY;
    l.property("Source Text").setValue(d);
    P(l).setValue([x, y]);
    return l;
}

// Entrance and exit vocabulary: a wipe for slabs, a short rise for text; reduced motion fades both.
function wipeIn(l, t, reduced, ms) {
    var d = (ms || 260) / 1000;
    if (reduced) { hold(S(l), 0, [100, 100]); anim(O(l), t, t + d, 0, 100); return; }
    anim(S(l), t, t + d, [0, 100], [100, 100]);
}
function wipeOut(l, t, reduced) {
    if (reduced) { anim(O(l), t, t + 0.18, 100, 0, inCubic); return; }
    anim(S(l), t, t + 0.18, [100, 100], [100, 0], inCubic);
}
function riseIn(l, t, reduced, dy) {
    var p = P(l).value, d = dy === undefined ? 12 : dy;
    anim(O(l), t, t + 0.2, 0, 100);
    if (!reduced && d) anim(P(l), t, t + 0.2, [p[0], p[1] + d], p);
}
function fadeOut(l, t, ms) { anim(O(l), t, t + (ms || 180) / 1000, 100, 0, inCubic); }

// The event card (Catalyst's mission card): a cobalt slab, a light caps title, one plain line.
function eventCard(c, name, title, line, tIn, tOut, reduced) {
    var x = 640, y = 290, w = 640, h = 128;
    var card = slab(c, name + " slab", COBALT, x, y, w, h);
    var mark = c.layers.addSolid(PAPER, name + " mark", 18, 18, 1);
    P(mark).setValue([x + 44, y + 50]); R(mark).setValue(45);
    var t1 = txt(c, name + " title", title, SAIRA, 38, PAPER, x + 76, y + 64);
    var t2 = txt(c, name + " line", line, ARCH_R, 21, PAPER, x + 76, y + 98);
    wipeIn(card, tIn, reduced);
    riseIn(mark, tIn + 0.08, reduced, 0);
    riseIn(t1, tIn + 0.08, reduced);
    riseIn(t2, tIn + 0.12, reduced);
    wipeOut(card, tOut, reduced);
    fadeOut(mark, tOut, 120); fadeOut(t1, tOut, 120); fadeOut(t2, tOut, 120);
}

function build(name, reduced) {
    var c = app.project.items.addComp(name, W, H, 1, DUR, FPS);
    plate(c, "01b_match_running", 0, HURT);
    plate(c, "06_hurt_from_right", HURT, SETTLE);
    plate(c, "07_hurt_settled", SETTLE, DOWN);
    plate(c, "08_down", DOWN, DUR);

    // Crosshair: the kit's paper cross with a navy keyline.
    var cross = [];
    var parts = [[22, 2, 0, 0], [2, 22, 0, 0]];
    for (var i = 0; i < 2; i++) {
        var k = c.layers.addSolid(NAVY, "Cross keyline " + i, parts[i][0] + 2, parts[i][1] + 2, 1); P(k).setValue([960, 540]);
        var p = c.layers.addSolid(PAPER, "Cross " + i, parts[i][0], parts[i][1], 1); P(p).setValue([960, 540]);
        cross.push(k, p);
    }

    // Top left: the floor tile (lift indicator) and the goal strip beside it. Calm play shows nothing else up here.
    var tile = slab(c, "Floor tile", COBALT, M, M, 112, 112);
    var num = txt(c, "Floor number", "4", SAIRA, 72, PAPER, M + 56, M + 78, "center");
    var of = txt(c, "Floor count", "OF 10", ARCH, 15, PAPER, M + 56, M + 100, "center");
    O(of).setValue(80);
    var strip = slab(c, "Goal strip", PAPER, M + 112, M + 30, 470, 52);
    var goalA = txt(c, "Goal find", "Find the briefcase", ARCH, 22, NAVY, M + 112 + 22, M + 64);
    var goalB = txt(c, "Goal lift", "Find the lift and get your firm aboard", ARCH, 22, NAVY, M + 112 + 22, M + 64);
    wipeIn(tile, BOOT, reduced, 240);
    riseIn(num, BOOT + 0.06, reduced);
    riseIn(of, BOOT + 0.1, reduced, 6);
    anim(O(of), BOOT + 0.1, BOOT + 0.3, 0, 80);
    wipeIn(strip, BOOT + 0.12, reduced);
    riseIn(goalA, BOOT + 0.2, reduced, 8);
    hold(O(goalB), 0, 0);
    fadeOut(goalA, TAKEN + 0.2, 140);
    riseIn(goalB, TAKEN + 0.3, reduced, 8);

    // Bottom left: health as five segments (Catalyst's pips), on a navy keyline so they read on white walls.
    var segs = [];
    for (i = 0; i < 5; i++) {
        var key = c.layers.addSolid(NAVY, "Health keyline " + i, 64, 14, 1);
        P(key).setValue([M + 32 + i * 70, H - M - 7]); O(key).setValue(55);
        var seg = slab(c, "Health " + i, PAPER, M + 2 + i * 70, H - M - 12, 60, 10);
        hold(O(key), 0, 0); anim(O(key), BOOT + 0.2 + i * 0.03, BOOT + 0.4 + i * 0.03, 0, 55);
        wipeIn(seg, BOOT + 0.2 + i * 0.03, reduced, 200);
        segs.push([key, seg]);
    }
    // 100 -> 62: segments 5 and 4 flash amber, then go; 4 keeps a tenth.
    var flash = [];
    for (i = 3; i < 5; i++) {
        var f = slab(c, "Health loss " + i, AMBER, M + 2 + i * 70, H - M - 12, 60, 10);
        hold(O(f), 0, 0); step(O(f), HURT, 0, 100); anim(O(f), HURT + 0.08, HURT + 0.36, 100, 0, inCubic);
        flash.push(f);
    }
    anim(S(segs[4][1]), HURT + 0.08, HURT + 0.3, [100, 100], [0, 100], inCubic);
    anim(S(segs[3][1]), HURT + 0.08, HURT + 0.3, [100, 100], [10, 100], inCubic);

    // Bottom right: the gun on a cobalt slab: big light count, the magazine small beside it.
    var gun = slab(c, "Ammo slab", COBALT, W - M - 236, H - M - 96, 236, 96, true);
    var gunName = txt(c, "Gun", "PISTOL", ARCH, 15, PAPER, W - M - 216, H - M - 66);
    O(gunName).setValue(80);
    var ammo = txt(c, "Ammo", "12", SAIRA, 64, PAPER, W - M - 216, H - M - 14);
    // Anchor near the count's centre so its punch grows in place.
    TR(ammo).property("Anchor Point").setValue([30, -22]);
    P(ammo).setValue([W - M - 216 + 30, H - M - 14 - 22]);
    var mag = txt(c, "Magazine", "/ 12", ARCH_R, 20, PAPER, W - M - 22, H - M - 18, "right");
    ammo.property("Source Text").expression =
        "var s=[" + SHOTS.join(",") + "]; var n=12; for (var i=0;i<s.length;i++) if (time>=s[i]) n--; n.toString()";
    wipeIn(gun, BOOT + 0.2, reduced);
    riseIn(gunName, BOOT + 0.28, reduced, 6); anim(O(gunName), BOOT + 0.28, BOOT + 0.48, 0, 80);
    riseIn(ammo, BOOT + 0.28, reduced);
    riseIn(mag, BOOT + 0.32, reduced, 6);
    // Each shot: the count punches 6% and settles in 120 ms (a hard cut in reduced motion).
    if (!reduced) for (i = 0; i < SHOTS.length; i++) anim(S(ammo), SHOTS[i], SHOTS[i] + 0.12, [106, 106], [100, 100]);

    // Hit marker: four paper ticks open out and fade (the combat HUD's existing timing, 180 ms).
    var tickDirs = [[-1, -1], [1, -1], [-1, 1], [1, 1]];
    for (i = 0; i < 4; i++) {
        var tk = c.layers.addSolid(PAPER, "Hit tick " + i, 10, 3, 1);
        R(tk).setValue(tickDirs[i][0] * tickDirs[i][1] > 0 ? 45 : -45);
        hold(O(tk), 0, 0); step(O(tk), HIT, 0, 100);
        anim(P(tk), HIT, HIT + 0.18, [960 + tickDirs[i][0] * 9, 540 + tickDirs[i][1] * 9], [960 + tickDirs[i][0] * 15, 540 + tickDirs[i][1] * 15]);
        anim(O(tk), HIT + 0.04, HIT + 0.18, 100, 0, inCubic);
    }

    // Damage from the right: one amber bar at the edge of the crosshair ring.
    var dmg = c.layers.addSolid(AMBER, "Damage right", 6, 90, 1);
    P(dmg).setValue([1130, 540]); hold(O(dmg), 0, 0); step(O(dmg), HURT, 0, 100);
    anim(O(dmg), HURT + 0.6, HURT + 1.2, 100, 0, inCubic);

    // Briefcase pinned to the right edge while it is off screen: the loose square, the distance counting down.
    var pinY = 470, pinX = W - M - 132;
    var pinChip = slab(c, "Pin chip", NAVY, pinX, pinY, 132, 44, true);
    O(pinChip).setValue(88);
    var pinTab = slab(c, "Pin edge", COBALT, W - M - 6, pinY, 6, 44);
    var sqK = c.layers.addSolid(PAPER, "Case square keyline", 20, 20, 1); P(sqK).setValue([pinX + 26, pinY + 22]);
    var sq = c.layers.addSolid(NAVY, "Case square", 12, 12, 1); P(sq).setValue([pinX + 26, pinY + 22]);
    var dist = txt(c, "Case distance", "24 m", ARCH, 19, PAPER, W - M - 18, pinY + 29, "right");
    dist.property("Source Text").expression =
        "var u=Math.min(Math.max((time-" + PIN + ")/" + (TAKEN - PIN - 0.3) + ",0),1); Math.round(24-18*u) + ' m'";
    var pinParts = [pinChip, pinTab, sqK, sq, dist];
    for (i = 0; i < pinParts.length; i++) {
        hold(O(pinParts[i]), 0, 0);
        var target = pinParts[i] === pinChip ? 88 : 100;
        anim(O(pinParts[i]), PIN, PIN + 0.2, 0, target);
        if (!reduced) { var pp = P(pinParts[i]).value; anim(P(pinParts[i]), PIN, PIN + 0.2, [pp[0] + 16, pp[1]], pp); }
        anim(O(pinParts[i]), TAKEN, TAKEN + 0.18, target, 0, inCubic);
    }

    // Events: one card at a time, centred above the crosshair.
    eventCard(c, "Brief", "FIND THE BRIEFCASE", "It's somewhere on this floor.", BRIEF, BRIEF_OUT, reduced);
    eventCard(c, "Taken", "CASE ACQUIRED", "Find the lift and get your firm aboard.", TAKEN, TAKEN_OUT, reduced);

    // Let go: the calm HUD steps back, a full-width cobalt band takes the lower third, the count beats each second.
    var calm = [tile, num, of, strip, goalB, gun, gunName, ammo, mag];
    for (i = 0; i < 5; i++) calm.push(segs[i][0], segs[i][1]);
    calm = calm.concat(cross);
    for (i = 0; i < calm.length; i++) fadeOut(calm[i], DOWN, 120);
    var band = slab(c, "Let go band", COBALT, 0, 700, W, 150);
    var lgT = txt(c, "Let go title", "YOU HAVE BEEN LET GO", SAIRA, 54, PAPER, 120, 778);
    var lgL = txt(c, "Let go line", "Back on this floor in", ARCH_R, 22, PAPER, 122, 816);
    var lgN = txt(c, "Let go count", "3", SAIRA, 96, PAPER, W - 120, 806, "right");
    TR(lgN).property("Anchor Point").setValue([-30, -36]);
    P(lgN).setValue([W - 120 - 30, 806 - 36]);
    lgN.property("Source Text").expression = "Math.min(3, Math.max(1, 3 - Math.floor(time - " + (DOWN + 0.5) + "))).toString()";
    wipeIn(band, DOWN + 0.1, reduced, 260);
    riseIn(lgT, DOWN + 0.2, reduced);
    riseIn(lgL, DOWN + 0.24, reduced);
    riseIn(lgN, DOWN + 0.28, reduced);
    if (!reduced) for (i = 1; i <= 2; i++) anim(S(lgN), DOWN + 0.5 + i, DOWN + 0.62 + i, [108, 108], [100, 100]);
    return c;
}

function withSound(name, picture) {
    var c = app.project.items.addComp(name, W, H, 1, DUR, FPS);
    c.layers.add(picture);
    var cues = [["UI_Notification", BRIEF], ["UI_BriefcaseTaken", TAKEN], ["UI_HitMarker", HIT],
                ["UI_Error", HURT], ["UI_Transition", DOWN], ["UI_CountdownTick", DOWN + 1.5], ["UI_CountdownTick", DOWN + 2.5]];
    var files = {};
    for (var i = 0; i < cues.length; i++) {
        if (!files[cues[i][0]]) files[cues[i][0]] = app.project.importFile(new ImportOptions(new File(SFX + cues[i][0] + ".wav")));
        var l = c.layers.add(files[cues[i][0]]);
        l.name = cues[i][0];
        l.startTime = cues[i][1];
    }
    return c;
}

withSound("HUD v3", build("HUD v3 picture", false));
withSound("HUD v3 reduced", build("HUD v3 reduced picture", true));
app.project.save(new File(ROOT + "hud_v3.ecproj"));
writeLn("saved " + ROOT + "hud_v3.ecproj");
