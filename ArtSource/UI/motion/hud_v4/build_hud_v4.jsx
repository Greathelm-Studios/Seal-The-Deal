// Seal the Deal: in-game HUD v4 motion mockup (2026-11-28): the HUD as part of the building, not a debug overlay.
// Rule: building hardware shows numbers (lift indicator, ammo, distance: navy panels, lit electric-blue digits, a cyan
// status light); paperwork shows words (goal memo, ID badge, notices: paper, cobalt letterhead, rubber stamps).
// Art bible §13 (elevator numbers, cyan status lights) and §15 (labels, stamps, contract formatting, firm branding).
// Colours are UiTokens; the rival would stamp in amber. Saira ExtraBold (the stamps) is not in the Unity kit yet.
// Plates: ../hud_v3/plates (the game with no HUD, FloorRace.unity, 2026-11-28).
// Motion: entrances ease-out <= 260 ms, exits ease-in 180 ms, stamps land in 140 ms; reduced motion fades instead.
// Run: ~/.local/bin/effectcraft-cli script ArtSource/UI/motion/hud_v4/build_hud_v4.jsx  -> hud_v4.ecproj

var ROOT = "/Users/adamf/Documents/GitHub/Seal-The-Deal/ArtSource/UI/motion/hud_v4/";
var PLATES = "/Users/adamf/Documents/GitHub/Seal-The-Deal/ArtSource/UI/motion/hud_v3/plates/";
var SFX = "/Users/adamf/Documents/GitHub/Seal-The-Deal/Assets/_Project/Audio/UI/";
var FPS = 60, DUR = 15.0, W = 1920, H = 1080, M = 48;

function hex(h) { return [((h >> 16) & 255) / 255, ((h >> 8) & 255) / 255, (h & 255) / 255]; }
var COBALT = hex(0x244FB9), ELECTRIC = hex(0x2879EF), CYAN = hex(0x20D4E6), PAPER = hex(0xF3F4F4), NAVY = hex(0x111B38),
    STAMP_RED = hex(0xD0232A),  // termination ink: the bible's "reserved warning colour"; not in UiTokens yet
    AMBER = hex(0xFF9E1B), INK2 = hex(0x434B61), INK3 = hex(0x596074), HAIR = hex(0xBDC0C7), SILVER = hex(0xC9CED3);
var SAIRA = ["Saira", "Expanded Light"], STAMP = ["Saira", "ExtraBold"], ARCH = ["Archivo", "SemiExpanded Medium"], ARCH_R = ["Archivo", "SemiExpanded"];

var BOOT = 0.4, BRIEF = 1.4, BRIEF_OUT = 3.3, PIN = 3.7, TAKEN = 6.2, TAKEN_OUT = 8.0;
var SHOTS = [8.4, 8.7, 9.0], HIT = 8.75, HURT = 9.8, SETTLE = 11.0, DOWN = 11.8;

function outQuart(u) { return 1 - Math.pow(1 - u, 4); }
function inCubic(u) { return u * u * u; }
function lerp(a, b, e) {
    if (a instanceof Array) { var r = []; for (var i = 0; i < a.length; i++) r.push(a[i] + (b[i] - a[i]) * e); return r; }
    return a + (b - a) * e;
}
function anim(prop, t0, t1, v0, v1, ease) {
    if (v0 === undefined || v1 === undefined || (typeof v0 === "number" && isNaN(v0))) throw new Error("anim " + prop.name + " " + t0 + " " + v0 + " " + v1);
    var f0 = Math.round(t0 * FPS), f1 = Math.round(t1 * FPS);
    for (var f = f0; f <= f1; f++) {
        var v = lerp(v0, v1, (ease || outQuart)(f1 === f0 ? 1 : (f - f0) / (f1 - f0)));
        try { prop.setValueAtTime(f / FPS, v); } catch (e) { throw new Error("anim " + prop.name + " on " + (prop.propertyGroup(prop.propertyDepth).name) + " t " + t0 + " v " + v); }
    }
}
function hold(prop, t, v) { prop.setValueAtTime(t, v); }
function step(prop, t, v0, v1) { prop.setValueAtTime(t - 1 / FPS, v0); prop.setValueAtTime(t, v1); }
function TR(l) { return l.property("Transform"); }
function P(l) { return TR(l).property("Position"); }
function O(l) { return TR(l).property("Opacity"); }
function S(l) { return TR(l).property("Scale"); }
function R(l) { return TR(l).property("Rotation"); }

var plates = {};
function plate(c, name, t0, t1) {
    if (!plates[name]) plates[name] = app.project.importFile(new ImportOptions(new File(PLATES + "plate_" + name + "_1080p.png")));
    var l = c.layers.add(plates[name]);
    l.name = "Plate " + name; l.inPoint = t0; l.outPoint = t1;
    return l;
}
// A rectangle positioned by its top-left corner; its anchor is the top-left too, unless one is given.
function box(c, name, col, x, y, w, h, ax, ay) {
    var l = c.layers.addSolid(col, name, w, h, 1);
    ax = ax === undefined ? 0 : ax; ay = ay === undefined ? 0 : ay;
    TR(l).property("Anchor Point").setValue([ax, ay]);
    P(l).setValue([x + ax, y + ay]);
    return l;
}
function txt(c, name, s, face, size, col, x, y, just, tracking) {
    var l = c.layers.addText(s);
    l.name = name;
    var d = l.property("Source Text").value;
    d.font = face[0]; d.fontStyle = face[1]; d.fontSize = size; d.fillColor = col;
    if (tracking) d.tracking = tracking;
    d.justification = just === "right" ? ParagraphJustification.RIGHT_JUSTIFY
        : just === "center" ? ParagraphJustification.CENTER_JUSTIFY : ParagraphJustification.LEFT_JUSTIFY;
    l.property("Source Text").setValue(d);
    P(l).setValue([x, y]);
    return l;
}
// Lit digits: the number, with a blurred copy behind it as the display's glow.
function digits(c, name, s, size, x, y, just, expr) {
    var glow = txt(c, name + " glow", s, SAIRA, size, ELECTRIC, x, y, just);
    var blur = glow.property("Effects").addProperty("ADBE Gaussian Blur 2");
    blur.property("Blurriness").setValue(size * 0.22);
    O(glow).setValue(85);
    var d = txt(c, name, s, SAIRA, size, ELECTRIC, x, y, just);
    if (expr) { glow.property("Source Text").expression = expr; d.property("Source Text").expression = expr; }
    return [glow, d];
}
function fadeIn(l, t, to, ms) { hold(O(l), 0, 0); anim(O(l), t, t + (ms || 200) / 1000, 0, to === undefined ? 100 : to); }
function fadeOut(l, t, from, ms) { anim(O(l), t, t + (ms || 180) / 1000, from === undefined ? 100 : from, 0, inCubic); }
// Moves a group of layers by (dx, dy) into place, or only fades them in reduced motion.
function arrive(layers, t, dx, dy, reduced, ms) {
    var d = (ms || 240) / 1000;
    for (var i = 0; i < layers.length; i++) {
        var l = layers[i], to = O(l).value;
        hold(O(l), 0, 0); anim(O(l), t, t + Math.min(d, 0.2), 0, to);
        if (!reduced) { var p = P(l).value; anim(P(l), t, t + d, [p[0] + dx, p[1] + dy], [p[0], p[1]]); }
    }
}
function leave(layers, t, dx, dy, reduced) {
    for (var i = 0; i < layers.length; i++) {
        var l = layers[i], from = O(l).valueAtTime(t, false);
        anim(O(l), t, t + 0.18, from, 0, inCubic);
        if (!reduced) { var p = P(l).valueAtTime(t, false); anim(P(l), t, t + 0.18, [p[0], p[1]], [p[0] + dx, p[1] + dy], inCubic); }
    }
}

// A stamp, drawn flat in its own comp (bold caps in a ruled box) and placed rotated as one layer.
// STYLE "ink": a rubber stamp; rough, bleeding edges and a little wobble; lands hard (140 ms from 135% scale).
// STYLE "digital": an e-signature; lit, scan-lined, resolves from blocks with a two-frame flicker (160 ms).
// Reduced motion: either one fades in over 140 ms.
var STYLE = "ink", stampCount = 0;
function stamp(c, name, word, cx, cy, size, angle, col, t, reduced) {
    var w = Math.round(word.length * size * 0.72 + size * 1.1), h = Math.round(size * 1.45), k = Math.max(4, Math.round(size / 9));
    var pad = 24, sw = w + pad * 2, sh = h + pad * 2;
    var digital = STYLE === "digital";
    var ink = digital && col !== STAMP_RED ? ELECTRIC : col;
    var sc = app.project.items.addComp(name + " art " + (++stampCount), sw, sh, 1, DUR, FPS);
    var rules = [[pad, pad, w, k], [pad, pad + h - k, w, k], [pad, pad, k, h], [pad + w - k, pad, k, h]];
    for (var i = 0; i < rules.length; i++) box(sc, "rule " + i, ink, rules[i][0], rules[i][1], rules[i][2], rules[i][3]);
    txt(sc, "word", word, STAMP, size, ink, sw / 2, sh / 2 + size * 0.36, "center", 40);

    var l = c.layers.add(sc);
    l.name = name;
    P(l).setValue([cx, cy]); R(l).setValue(angle);
    var fx = l.property("Effects");
    hold(O(l), 0, 0);
    if (!digital) {
        var rough = fx.addProperty("ADBE Roughen Edges");
        rough.property("Border").setValue(Math.max(1.5, size * 0.05));
        rough.property("Edge Sharpness").setValue(1.6);
        rough.property("Scale").setValue(55);
        var wob = fx.addProperty("ADBE Turbulent Displace");
        wob.property("Amount").setValue(2.5);
        wob.property("Size").setValue(14);
        step(O(l), t, 0, 86);
        if (!reduced) anim(S(l), t, t + 0.14, [135, 135], [100, 100]);
        else anim(O(l), t, t + 0.14, 0, 86);
    } else {
        var glow = fx.addProperty("ADBE Glo2");
        glow.property("Glow Radius").setValue(8);
        glow.property("Glow Intensity").setValue(0.6);
        var lines = fx.addProperty("ADBE Venetian Blinds");
        lines.property("Direction").setValue(90);
        lines.property("Width").setValue(3);
        lines.property("Transition Completion").setValue(14);
        if (!reduced) {
            var mo = fx.addProperty("ADBE Mosaic");
            var hb = mo.property("Horizontal Blocks"), vb = mo.property("Vertical Blocks");
            step(hb, t, 6, 6); step(vb, t, 2, 2); step(hb, t + 0.05, 6, 18); step(vb, t + 0.05, 2, 6); step(hb, t + 0.1, 18, 600); step(vb, t + 0.1, 6, 300);
            step(O(l), t, 0, 90); step(O(l), t + 0.033, 90, 35); step(O(l), t + 0.066, 35, 95);
        } else anim(O(l), t, t + 0.14, 0, 95);
    }
    return { parts: [l] };
}

// A memo dropped into view from above: paper, a cobalt letterhead with the firm, a sentence, a stamp.
function memo(c, name, title, line, word, tIn, tOut, reduced) {
    var x = 700, y = 250, w = 520, h = 176;
    var shadow = box(c, name + " shadow", NAVY, x + 8, y + 10, w, h); O(shadow).setValue(22);
    var sheet = box(c, name + " sheet", PAPER, x, y, w, h);
    var head = box(c, name + " letterhead", COBALT, x, y, w, 10);
    var firm = txt(c, name + " firm", "Ashcombe & Pryce", ARCH, 15, COBALT, x + 28, y + 44);
    var kind = txt(c, name + " kind", "Memo", ARCH_R, 15, INK3, x + w - 28, y + 44, "right");
    var rule = box(c, name + " rule", HAIR, x + 28, y + 58, w - 56, 1);
    var t1 = txt(c, name + " title", title, ARCH, 28, NAVY, x + 28, y + 104);
    var t2 = txt(c, name + " line", line, ARCH_R, 19, INK2, x + 28, y + 140);
    var sheetParts = [shadow, sheet, head, firm, kind, rule, t1, t2];
    arrive(sheetParts, tIn, 0, -28, reduced, 260);
    var st = stamp(c, name + " stamp", word, x + w - 118, y + 132, 26, -8, COBALT, tIn + 0.32, reduced);
    leave(sheetParts.concat(st.parts), tOut, 0, -20, reduced);
}

function build(name, reduced) {
    var c = app.project.items.addComp(name, W, H, 1, DUR, FPS);
    plate(c, "01b_match_running", 0, HURT);
    plate(c, "06_hurt_from_right", HURT, SETTLE);
    plate(c, "07_hurt_settled", SETTLE, DOWN);
    plate(c, "08_down", DOWN, DUR);

    var cross = [];
    var arms = [[22, 2], [2, 22]];
    for (var i = 0; i < 2; i++) {
        var kl = box(c, "Cross keyline " + i, NAVY, 960 - (arms[i][0] + 2) / 2, 540 - (arms[i][1] + 2) / 2, arms[i][0] + 2, arms[i][1] + 2);
        var cr = box(c, "Cross " + i, PAPER, 960 - arms[i][0] / 2, 540 - arms[i][1] / 2, arms[i][0], arms[i][1]);
        cross.push(kl, cr);
    }

    // Top left: the lift indicator (hardware), and the floor brief pinned beside it (paperwork).
    var lift = box(c, "Lift panel", NAVY, M, M, 128, 112);
    var liftLight = box(c, "Lift light", CYAN, M + 108, M + 12, 8, 8);
    var floorD = digits(c, "Floor", "4", 76, M + 64, M + 82, "center");
    var floorOf = txt(c, "Floor of", "OF 10", ARCH, 14, ELECTRIC, M + 64, M + 102, "center", 60);
    O(floorOf).setValue(75);
    var brief = box(c, "Brief slip", PAPER, M + 128, M + 22, 420, 68);
    var briefHead = box(c, "Brief letterhead", COBALT, M + 128, M + 22, 4, 68);
    var briefFirm = txt(c, "Brief firm", "Ashcombe & Pryce", ARCH, 13, COBALT, M + 128 + 22, M + 46);
    var goalA = txt(c, "Goal find", "Find the briefcase", ARCH, 21, NAVY, M + 128 + 22, M + 74);
    var goalB = txt(c, "Goal lift", "Find the lift and get your firm aboard", ARCH, 21, NAVY, M + 128 + 22, M + 74);
    arrive([lift, liftLight, floorD[0], floorD[1], floorOf], BOOT, 0, -16, reduced);
    arrive([brief, briefHead, briefFirm, goalA], BOOT + 0.08, -16, 0, reduced);
    leave([goalA], TAKEN + 0.36, 0, -8, reduced);
    arrive([goalB], TAKEN + 0.5, 0, 8, reduced, 200);
    // The status light blinks once as each floor brief changes.
    if (!reduced) { anim(O(liftLight), TAKEN + 0.36, TAKEN + 0.5, 100, 20); anim(O(liftLight), TAKEN + 0.5, TAKEN + 0.7, 20, 100); }

    // Bottom left: the ID badge, health as the bar along its foot.
    var bx = M, by = H - M - 104;
    var clip = box(c, "Badge clip", SILVER, bx + 130, by - 10, 44, 14);
    var badge = box(c, "Badge", PAPER, bx, by, 304, 104);
    var photo = box(c, "Badge photo", COBALT, bx + 14, by + 14, 58, 70);
    var initial = txt(c, "Badge initial", "A", SAIRA, 38, PAPER, bx + 43, by + 64, "center");
    var bFirm = txt(c, "Badge firm", "Ashcombe & Pryce", ARCH, 12, COBALT, bx + 86, by + 30);
    var bName = txt(c, "Badge name", "Adam", ARCH, 22, NAVY, bx + 86, by + 58);
    var bRole = txt(c, "Badge role", "Associate", ARCH_R, 14, INK3, bx + 86, by + 78);
    var track = box(c, "Health track", HAIR, bx + 86, by + 88, 202, 6);
    var fill = box(c, "Health", COBALT, bx + 86, by + 88, 202, 6);
    var loss = box(c, "Health loss", AMBER, bx + 86 + 202 * 0.62, by + 88, 202 * 0.38, 6);
    hold(O(loss), 0, 0); step(O(loss), HURT, 0, 100); anim(O(loss), HURT + 0.1, HURT + 0.45, 100, 0, inCubic);
    anim(S(fill), HURT + 0.1, HURT + 0.35, [100, 100], [62, 100], inCubic);
    var badgeParts = [clip, badge, photo, initial, bFirm, bName, bRole, track, fill];
    arrive(badgeParts, BOOT + 0.16, 0, 20, reduced);
    if (!reduced) {
        // The badge swings a little on the hit, like it hangs from a lanyard.
        var swing = c.layers.addNull(); swing.name = "Badge swing"; P(swing).setValue([bx + 152, by - 6]);
        for (i = 0; i < badgeParts.length; i++) { var bp = P(badgeParts[i]).valueAtTime(0, false); badgeParts[i].parent = swing; }
        anim(R(swing), HURT, HURT + 0.12, 0, -3.5); anim(R(swing), HURT + 0.12, HURT + 0.5, -3.5, 0);
        loss.parent = swing;
    }

    // Bottom right: the gun's counter, the same hardware as the lift panel.
    var gx = W - M - 232, gy = H - M - 104;
    var gun = box(c, "Gun panel", NAVY, gx, gy, 232, 104);
    var gunLight = box(c, "Gun light", CYAN, gx + 212, gy + 12, 8, 8);
    var gunName = txt(c, "Gun name", "PISTOL", ARCH, 13, ELECTRIC, gx + 20, gy + 28, "left", 60);
    O(gunName).setValue(75);
    var ammoExpr = "var s=[" + SHOTS.join(",") + "]; var n=12; for (var i=0;i<s.length;i++) if (time>=s[i]) n--; (n<10?'0':'')+n";
    var ammo = digits(c, "Ammo", "12", 62, gx + 20, gy + 86, "left", ammoExpr);
    var mag = txt(c, "Magazine", "/ 12", ARCH_R, 18, ELECTRIC, gx + 212, gy + 86, "right");
    O(mag).setValue(75);
    arrive([gun, gunLight, gunName, ammo[0], ammo[1], mag], BOOT + 0.22, 0, 20, reduced);
    // Each shot: the light flickers and the glow spikes.
    for (i = 0; i < SHOTS.length; i++) {
        anim(O(ammo[0]), SHOTS[i], SHOTS[i] + 0.12, 100, 85);
        if (!reduced) { anim(O(gunLight), SHOTS[i], SHOTS[i] + 0.05, 100, 15); anim(O(gunLight), SHOTS[i] + 0.05, SHOTS[i] + 0.12, 15, 100); }
    }

    // Hit marker and damage direction stay simple and central: they are aim feedback, not paperwork.
    var dirs = [[-1, -1], [1, -1], [-1, 1], [1, 1]];
    for (i = 0; i < 4; i++) {
        var tk = c.layers.addSolid(PAPER, "Hit tick " + i, 10, 3, 1);
        R(tk).setValue(dirs[i][0] * dirs[i][1] > 0 ? 45 : -45);
        hold(O(tk), 0, 0); step(O(tk), HIT, 0, 100);
        anim(P(tk), HIT, HIT + 0.18, [960 + dirs[i][0] * 9, 540 + dirs[i][1] * 9], [960 + dirs[i][0] * 15, 540 + dirs[i][1] * 15]);
        anim(O(tk), HIT + 0.04, HIT + 0.18, 100, 0, inCubic);
    }
    var dmg = box(c, "Damage right", AMBER, 1127, 495, 6, 90);
    hold(O(dmg), 0, 0); step(O(dmg), HURT, 0, 100); anim(O(dmg), HURT + 0.6, HURT + 1.2, 100, 0, inCubic);

    // The briefcase, off screen right: a small display chip on the edge, distance in lit digits.
    var px = W - M - 150, py = 470;
    var chip = box(c, "Case chip", NAVY, px, py, 150, 52);
    var edge = box(c, "Case chip edge", CYAN, W - M - 4, py, 4, 52);
    var sqK = box(c, "Case square", PAPER, px + 16, py + 16, 20, 20);
    var sqI = box(c, "Case square inner", NAVY, px + 20, py + 20, 12, 12);
    var dist = digits(c, "Case distance", "24", 30, px + 104, py + 38, "right",
        "var u=Math.min(Math.max((time-" + PIN + ")/" + (TAKEN - PIN - 0.3) + ",0),1); Math.round(24-18*u).toString()");
    var unit = txt(c, "Case unit", "m", ARCH, 15, ELECTRIC, px + 110, py + 37);
    var pinParts = [chip, edge, sqK, sqI, dist[0], dist[1], unit];
    arrive(pinParts, PIN, 16, 0, reduced, 200);
    leave(pinParts, TAKEN, 16, 0, reduced);

    memo(c, "Brief", "Find the briefcase.", "It's somewhere on this floor.", "PRIORITY", BRIEF, BRIEF_OUT, reduced);
    memo(c, "Taken", "Briefcase secured.", "Halloran Voss will want it back.", "ACQUIRED", TAKEN, TAKEN_OUT, reduced);

    // Let go: the desk HUD steps back; a termination notice slides up, the stamp lands, the lift-style counter counts.
    var calm = [lift, liftLight, floorD[0], floorD[1], floorOf, brief, briefHead, briefFirm, goalB,
                gun, gunLight, gunName, ammo[0], ammo[1], mag].concat(badgeParts).concat(cross);
    for (i = 0; i < calm.length; i++) fadeOut(calm[i], DOWN, O(calm[i]).valueAtTime(DOWN, false), 140);
    var nx = 560, ny = 610, nw = 800, nh = 290;
    var nShadow = box(c, "Notice shadow", NAVY, nx + 10, ny + 12, nw, nh); O(nShadow).setValue(22);
    var notice = box(c, "Notice", PAPER, nx, ny, nw, nh);
    var nHead = box(c, "Notice letterhead", COBALT, nx, ny, nw, 12);
    var nFirm = txt(c, "Notice firm", "Ashcombe & Pryce", ARCH, 16, COBALT, nx + 36, ny + 52);
    var nKind = txt(c, "Notice kind", "Human Resources", ARCH_R, 16, INK3, nx + nw - 36, ny + 52, "right");
    var nRule = box(c, "Notice rule", HAIR, nx + 36, ny + 68, nw - 72, 1);
    var nTitle = txt(c, "Notice title", "Notice of termination", ARCH, 34, NAVY, nx + 36, ny + 124);
    var nLine = txt(c, "Notice line", "Effective immediately.", ARCH_R, 20, INK2, nx + 36, ny + 166);
    var backIn = txt(c, "Back in", "Back on this floor in", ARCH_R, 15, INK3, nx + nw - 36, ny + 104, "right");
    var cPanel = box(c, "Count panel", NAVY, nx + nw - 136, ny + 120, 100, 112);
    var count = digits(c, "Count", "3", 76, nx + nw - 86, ny + 204, "center",
        "Math.min(3, Math.max(1, 3 - Math.floor(time - " + (DOWN + 0.6) + "))).toString()");
    var noticeParts = [nShadow, notice, nHead, nFirm, nKind, nRule, nTitle, nLine, backIn, cPanel, count[0], count[1]];
    arrive(noticeParts, DOWN + 0.1, 0, 60, reduced, 260);
    stamp(c, "Let go stamp", "LET GO", nx + 250, ny + 228, 46, -7, STAMP_RED, DOWN + 0.5, reduced);
    return c;
}

function withSound(name, picture) {
    var c = app.project.items.addComp(name, W, H, 1, DUR, FPS);
    c.layers.add(picture);
    var cues = [["UI_Notification", BRIEF], ["UI_Confirm", BRIEF + 0.32], ["UI_BriefcaseTaken", TAKEN], ["UI_Confirm", TAKEN + 0.32],
                ["UI_HitMarker", HIT], ["UI_Error", HURT], ["UI_Transition", DOWN], ["UI_Confirm", DOWN + 0.5],
                ["UI_CountdownTick", DOWN + 1.6], ["UI_CountdownTick", DOWN + 2.6]];
    var files = {};
    for (var i = 0; i < cues.length; i++) {
        if (!files[cues[i][0]]) files[cues[i][0]] = app.project.importFile(new ImportOptions(new File(SFX + cues[i][0] + ".wav")));
        var l = c.layers.add(files[cues[i][0]]);
        l.name = cues[i][0]; l.startTime = cues[i][1];
    }
    return c;
}

STYLE = "ink";
withSound("HUD v4 ink", build("HUD v4 ink picture", false));
withSound("HUD v4 ink reduced", build("HUD v4 ink reduced picture", true));
STYLE = "digital";
withSound("HUD v4 digital", build("HUD v4 digital picture", false));
withSound("HUD v4 digital reduced", build("HUD v4 digital reduced picture", true));
app.project.save(new File(ROOT + "hud_v4.ecproj"));
writeLn("saved " + ROOT + "hud_v4.ecproj");
