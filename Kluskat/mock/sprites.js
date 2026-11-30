// Mock only: a JS port of Kluskat.WebApp/Kat/KatSprite.cs, plus a first draft of the rabbit.
// Same canvas (26 wide, 22 rows, 6 rows of headroom), same layer order: base, form, face, accessory.

const BREEDTE = 26;
const KOP = 6;

const KLEUREN = {
    o: '#3b2417', a: '#f2a65a', b: '#d9823b', s: '#c46a2c', c: '#fff1dc', p: '#f49ca6', k: '#f7b6a0',
    e: '#2b1b12', w: '#ffffff', r: '#e0464e', R: '#a3262f', y: '#f7c948', Y: '#c98f22', u: '#5b8def',
    U: '#3459b8', g: '#46b07a', G: '#2b7d52', x: '#fffdf8', X: '#ddd5c8', l: '#d6eef8', t: '#ffe680',
};

// The rabbit's own fur: a grey "Hollander" (Dutch rabbit) with a white blaze and collar.
const KONIJN_KLEUREN = Object.assign({}, KLEUREN, {
    a: '#a49cb4', b: '#857c98', s: '#6c6480', c: '#fffaf2', k: '#f4b3b8', x: '#ffffff', X: '#e4ddd6',
});

// Fur colours: overrides of an animal's base palette. Dark coats get amber eyes so the eyes show.
const VACHTEN = {
    kat: {
        rood: {},
        grijs: { a: '#aaa6a3', b: '#8b8783', s: '#6e6966', c: '#f4f0ea', k: '#f2b8b0' },
        zwart: { a: '#4b4753', b: '#3a3642', s: '#58535f', c: '#5f5a68', k: '#c98a92', e: '#e2b33c' },
        wit: { a: '#f6f3ef', b: '#ddd6cd', s: '#ebe5dd', c: '#ffffff' },
        lapjes: { a: '#463830', b: '#352a24', s: '#e08a3e', c: '#fff1dc', e: '#e2b33c' },
    },
    konijn: {
        grijs: {},
        bruin: { a: '#7c5747', b: '#5f4135', s: '#4c3329' },
        zwart: { a: '#4b4753', b: '#3a3642', s: '#34303b', e: '#e2b33c' },
        wit: { a: '#f6f3ef', b: '#ddd6cd', s: '#cfc7bd', c: '#ffffff', e: '#c2405a' },
        wildkleur: { a: '#a78b6c', b: '#876a50', s: '#6c543e', c: '#f0e4d3' },
    },
};

const KAT = {
    basis: [
        '...o..............o.......',
        '..oao............oao......',
        '..oapo..........opao......',
        '.oappao........oappao.....',
        '.oappaooooooooooappao.....',
        '.oaaaaaasassasaaaaaao.....',
        'oaaaaaweasaasaweaaaaao....',
        'oaaaaaeeaaaaaaeeaaaaao....',
        'oaaaaaeeaaaaaaeeaaaaao....',
        'oaaakaacccppcccaakaaao....',
        'oaaaaaccocoococcaaaaao....',
        '.oaaaccccoccoccccaaao.....',
        '..oaaaccccccccccaaao...oo.',
        '...obaaccccccccaabo...osao',
        '..obaaaaccccccaaaabo..oabo',
        '..obasaaccccccaasabo..oabo',
        '.obaaaaaccccccaaaaabo.osso',
        '.obasaaaccccccaaasabo.oabo',
        '.obaaaaaaccccaaaaaabo.oabo',
        '.obaaaocccoocccoaaaboosso.',
        '.obbbbocccoocccobbbboabo..',
        '..ooooooooooooooooooooo...',
    ],
    kleuren: KLEUREN,
    ogen: [...blok(6, 6, 3, 2), ...blok(6, 14, 3, 2)],
    jongOgen: [...blok(6, 5, 3, 3), ...blok(6, 14, 3, 3)],
    onderOog: 8,
    boogjes: [[7, 6], [7, 7], [8, 5], [8, 8], [7, 14], [7, 15], [8, 13], [8, 16]],
    blijeMond: { rij: 11, kolom: 10, rijen: ['pp', 'oo'] },
    vormLagen: {
        jong: [],
        volwassen: [],
        majesteit: [
            { rij: -2, kolom: 3, rijen: ['o', 'o'] },
            { rij: -2, kolom: 18, rijen: ['o', 'o'] },
            { rij: 13, kolom: 5, rijen: ['cccccccccccc'] },
            { rij: 14, kolom: 4, rijen: ['cccccccccccccc'] },
            { rij: 15, kolom: 4, rijen: ['cc.cc.cc.cc.cc'] },
        ],
    },
    glans: [
        { rij: -5, kolom: 0, rijen: ['.t.', 'ttt', '.t.'] },
        { rij: 1, kolom: 22, rijen: ['.t.', 'ttt', '.t.'] },
    ],
    accessoires: {
        feestmuts: [
            { rij: -6, kolom: 9, rijen: ['.oo.', 'orro', '.oo.'] },
            { rij: -3, kolom: 7, rijen: ['..oyuo..', '..ouyo..', '.oyuyuo.', '.ouyuyo.', 'oyuyuyuo', 'ouyuyuyo', 'oooooooo'] },
        ],
        strikje: [{ rij: 13, kolom: 7, rijen: ['oo....oo', 'orooooro', 'orrRRrro', 'orooooro', 'oo....oo'] }],
        bril: [{ rij: 5, kolom: 4, rijen: ['.ooo.....ooo.', 'o~~~ooooo~~~o', 'o~~~o...o~~~o', 'o~~~o...o~~~o', '.ooo.....ooo.'] }],
        sjaal: [{ rij: 12, kolom: 2, rijen: ['.oooooooooooooooo.', 'ogGggGggGggGggGggo', 'ogGggGggGggGggGggo', '.ooooooooooogGgoo.', '...........ogGgo..', '...........ogGgo..', '...........oxxxo..', '...........ooooo..'] }],
        koksmuts: [{ rij: -5, kolom: 6, rijen: ['...oooo...', '.ooxxxxoo.', 'oxxxxxxxxo', 'oxxXxxxXxo', 'oxxxxxxxxo', '.oXxxxxXo.', '.oxxxxxxo.', '.oXXXXXXo.', '.oxxxxxxo.', '.oooooooo.'] }],
        bloem: [{ rij: -1, kolom: 4, rijen: ['.oo.oo.', 'oxxoxxo', 'oxxyxxo', '.oyYyo.', 'oxxyxxo', 'oxxoxxo', '.oo.oo.'] }],
        kroon: [{ rij: -2, kolom: 7, rijen: ['y..yy..y', 'o..oo..o', 'oyoyyoyo', 'oyyrryyo', 'oYYYYYYo', 'oooooooo'] }],
    },
};

// The rabbit: ears are a form layer (a young rabbit has short ones), so the base starts at the head.
const KONIJN = {
    basis: [
        '..........................',
        '..........................',
        '..........................',
        '..........................',
        '..........................',
        '..........................',
        '..........................',
        '....oaaaaaoooaaaaao.......',
        '...oaaaaaacccaaaaaao......',
        '..oaaaweaacccaaweaaao.....',
        '..oaaaeeaacccaaeeaaao.....',
        '..oaaaeeaacccaaeeaaao.....',
        '.oaaakkacccpcccakkaaao....',
        '.oaaaaaacccocccaaaaaao....',
        '..oaaaacccococccaaaao.....',
        '...oaacccccccccccaao......',
        '..obcccccccccccccccbo.....',
        '.obaaacccccccccccaaabooo..',
        '.obaaaacccccccccaaaaboxxo.',
        '.obaaaaacccccccaaaaaboxXo.',
        '.obbbboccccoccccobbbbooo..',
        '..oooooooooooooooooooo....',
    ],
    kleuren: KONIJN_KLEUREN,
    ogen: [...blok(9, 6, 3, 2), ...blok(9, 15, 3, 2)],
    jongOgen: [...blok(9, 5, 3, 3), ...blok(9, 15, 3, 3)],
    onderOog: 11,
    jongOnderOog: 11,
    boogjes: [[10, 6], [10, 7], [11, 5], [11, 8], [10, 15], [10, 16], [11, 14], [11, 17]],
    blijeMond: { rij: 13, kolom: 10, rijen: ['ooo', 'opo'] },
    vormLagen: {
        jong: [{ rij: 3, kolom: 5, rijen: ['.ooo.....ooo.', 'oaaao...oaaao', 'oapao...oapao', 'oapao...oapao'] }],
        volwassen: [{ rij: 0, kolom: 5, rijen: ['.ooo.....ooo.', 'oaaao...oaaao', 'oapao...oapao', 'oapao...oapao', 'oapao...oapao', 'oapao...oapao', 'oapao...oapao'] }],
        majesteit: [
            { rij: -2, kolom: 7, rijen: ['o.......o', 'o.......o'] },
            { rij: 0, kolom: 5, rijen: ['.ooo.....ooo.', 'oaaao...oaaao', 'oapao...oapao', 'oapao...oapao', 'oapao...oapao', 'oapaoo.ooapao', 'oapaoco.oapao'] },
            { rij: 5, kolom: 10, rijen: ['.o.', 'oco', 'ccc'] },
            { rij: 9, kolom: 0, rijen: ['.oo', 'oaa', '.oa', 'oa.', '.o.'] },
            { rij: 9, kolom: 20, rijen: ['oo.', 'aao', 'ao.', '.ao', '.o.'] },
        ],
    },
    glans: [
        { rij: -5, kolom: 1, rijen: ['.t.', 'ttt', '.t.'] },
        { rij: 2, kolom: 21, rijen: ['.t.', 'ttt', '.t.'] },
    ],
    accessoires: {
        feestmuts: [
            { rij: -3, kolom: 9, rijen: ['.oo.', 'orro', '.oo.'] },
            { rij: 0, kolom: 7, rijen: ['..oyuo..', '..ouyo..', '.oyuyuo.', '.ouyuyo.', 'oyuyuyuo', 'ouyuyuyo', 'oooooooo'] },
        ],
        strikje: [{ rij: 15, kolom: 8, rijen: ['oo...oo', 'oroooro', 'orrRrro', 'oroooro', 'oo...oo'] }],
        bloem: [{ rij: 0, kolom: 1, rijen: ['.oo.oo.', 'oxxoxxo', 'oxxyxxo', '.oyYyo.', 'oxxyxxo', 'oxxoxxo', '.oo.oo.'] }],
        kroon: [{ rij: 2, kolom: 7, rijen: ['y..yy..y', 'o..oo..o', 'oyoyyoyo', 'oyyrryyo', 'oYYYYYYo', 'oooooooo'] }],
        bril: [{ rij: 8, kolom: 4, rijen: ['.ooo.......ooo.', 'o~~~ooooooo~~~o', 'o~~~o.....o~~~o', 'o~~~o.....o~~~o', '.ooo.......ooo.'] }],
        sjaal: [{ rij: 15, kolom: 2, rijen: ['.oooooooooooooooo.', 'ogGggGggGggGggGggo', '.ooooooooooogGgoo.', '...........ogGgo..', '...........oxxxo..', '...........ooooo..'] }],
        koksmuts: [{ rij: -2, kolom: 6, rijen: ['...oooo...', '.ooxxxxoo.', 'oxxxxxxxxo', 'oxxXxxxXxo', 'oxxxxxxxxo', '.oXxxxxXo.', '.oxxxxxxo.', '.oXXXXXXo.', '.oxxxxxxo.', '.oooooooo.'] }],
    },
};

function blok(rij, kolom, hoogte, breedte) {
    const cellen = [];
    for (let r = rij; r < rij + hoogte; r++) {
        for (let k = kolom; k < kolom + breedte; k++) {
            cellen.push([r, k]);
        }
    }
    return cellen;
}

function leeg(dier) {
    return Array.from({ length: KOP + dier.basis.length }, () => Array(BREEDTE).fill('.'));
}

function verf(pixels, y, x, teken) {
    if (teken === '.' || y < 0 || y >= pixels.length || x < 0 || x >= BREEDTE) {
        return;
    }
    if (teken !== '~') {
        pixels[y][x] = teken;
    } else if ('abcsk'.includes(pixels[y][x])) {
        pixels[y][x] = 'l';
    }
}

function leggen(pixels, laag) {
    laag.rijen.forEach((regel, r) => [...regel].forEach((teken, k) => verf(pixels, laag.rij + r + KOP, laag.kolom + k, teken)));
}

function ogen(pixels, cellen, kleur) {
    cellen.forEach(([rij, kolom]) => { pixels[rij + KOP][kolom] = kleur(rij, kolom); });
}

function schilderen(dier, houding, vorm, accessoire) {
    const pixels = leeg(dier);
    leggen(pixels, { rij: 0, kolom: 0, rijen: dier.basis });
    (dier.vormLagen[vorm] || []).forEach(laag => leggen(pixels, laag));

    let oog = dier.ogen;
    if (vorm === 'jong') {
        ogen(pixels, dier.ogen, () => 'a');
        const eerste = dier.jongOgen[0][0];
        const linksBoven = [dier.jongOgen[0], dier.jongOgen[3 * 3]].map(([r, k]) => `${r},${k}`);
        ogen(pixels, dier.jongOgen, (r, k) => (r === eerste && linksBoven.includes(`${r},${k}`) ? 'w' : 'e'));
        oog = dier.jongOgen;
    }
    if (vorm === 'majesteit' && dier === KAT) {
        // the cat's majesty layers are already in vormLagen
    }

    const onder = Math.max(...oog.map(([r]) => r));
    if (houding === 'blij') {
        ogen(pixels, oog, () => 'a');
        ogen(pixels, dier.boogjes, () => 'o');
        leggen(pixels, dier.blijeMond);
    } else if (houding === 'slaap') {
        ogen(pixels, oog, r => (r === onder ? 'o' : 'a'));
    }

    (dier.accessoires[accessoire] || []).forEach(laag => leggen(pixels, laag));
    return { pixels, oog, onder };
}

function rechthoeken(pixels, kleuren, yVerschuiving) {
    let uit = '';
    pixels.forEach((rij, y) => {
        let x = 0;
        while (x < BREEDTE) {
            const teken = rij[x];
            let eind = x + 1;
            while (eind < BREEDTE && rij[eind] === teken) {
                eind++;
            }
            if (teken !== '.' && kleuren[teken]) {
                uit += `<rect x="${x}" y="${y + yVerschuiving}" width="${eind - x}" height="1" fill="${kleuren[teken]}"/>`;
            }
            x = eind;
        }
    });
    return uit;
}

// The pixel cat or rabbit as an inline SVG, with the same class names the real CSS animates.
function dierSvg(soort, houding = 'zit', vorm = 'volwassen', accessoire = '', kop = false, vacht = '') {
    const basis = soort === 'konijn' ? KONIJN : KAT;
    const dier = Object.assign({}, basis, { kleuren: Object.assign({}, basis.kleuren, (VACHTEN[soort === 'konijn' ? 'konijn' : 'kat'] || {})[vacht] || {}) });
    const { pixels, oog, onder } = schilderen(dier, houding, vorm, accessoire);
    const hoogte = dier.basis.length;
    const vormKlasse = vorm === 'jong' ? 'kat-kitten' : vorm === 'majesteit' ? 'kat-majesteit' : 'kat-volwassen';
    const viewBox = kop ? (soort === 'konijn' ? '0 0 23 16' : '0 0 22 13') : `0 ${-KOP} ${BREEDTE} ${KOP + hoogte + 1}`;
    let svg = `<svg class="${kop ? 'kopje' : `kat kat-${houding} ${vormKlasse}`}" viewBox="${viewBox}" xmlns="http://www.w3.org/2000/svg" shape-rendering="crispEdges" aria-hidden="true">`;
    svg += `<rect class="kat-schaduw" x="3" y="${hoogte}" width="21" height="1"/>`;
    svg += '<g class="kat-lijf">' + rechthoeken(pixels, dier.kleuren, -KOP);
    if (houding === 'zit' && !kop) {
        const knipper = leeg(dier);
        ogen(knipper, oog, r => (r === onder ? 'o' : 'a'));
        svg += '<g class="kat-knipper">' + rechthoeken(knipper, dier.kleuren, -KOP) + '</g>';
    }
    svg += '</g>';
    if (vorm === 'majesteit' && !kop) {
        const glans = leeg(dier);
        dier.glans.forEach(laag => leggen(glans, laag));
        svg += '<g class="kat-glans">' + rechthoeken(glans, dier.kleuren, -KOP) + '</g>';
    }
    return svg + '</svg>';
}

// Small pixel icons in the style of Pictogram.cs: the existing flame, plus the cheer stickers.
const PICTO_KLEUREN = {
    o: '#3b2417', r: '#e8553e', R: '#a3262f', y: '#f7c948', Y: '#c98f22', u: '#7fb2f0', U: '#3f74c9',
    w: '#ffffff', p: '#f49ca6', g: '#46b07a', G: '#2b7d52', n: '#f08a2c', N: '#c4621a', b: '#5aa0e8',
};

const PICTOGRAMMEN = {
    vlam: ['...o...', '..oro..', '..orro.', '.oryro.', '.oryyro', 'oryyyro', 'oryyyro', '.ooooo.'],
    hart: ['.oo.oo.', 'orrorro', 'orwrrro', 'orrrrro', '.orrro.', '..oro..', '...o...'],
    ster: ['...o...', '..oyo..', 'ooyyyoo', 'oyywyyo', '.oyyyo.', '.oyoyo.', '.oo.oo.'],
    wortel: ['....g.g', '...gGg.', '..ooGo.', '.onnno.', '.onNo..', 'onno...', 'ono....', 'oo.....'],
    vis: ['.......', '.ooo..o', 'obbbooo', 'obwbbbo', 'obbbooo', '.ooo..o', '.......'],
    duim: ['..oo...', '..oyo..', '.ooyooo', 'oyyyyyo', 'oyyyyyo', 'oyyyyyo', '.ooooo.'],
};

function pictogram(naam, klasse = '') {
    const rijen = PICTOGRAMMEN[naam];
    const pixels = rijen.map(r => [...r]);
    let svg = `<svg class="pictogram pictogram-${naam} ${klasse}" viewBox="0 0 ${rijen[0].length} ${rijen.length}" xmlns="http://www.w3.org/2000/svg" shape-rendering="crispEdges" aria-hidden="true">`;
    pixels.forEach((rij, y) => rij.forEach((t, x) => {
        if (t !== '.' && PICTO_KLEUREN[t]) {
            svg += `<rect x="${x}" y="${y}" width="1" height="1" fill="${PICTO_KLEUREN[t]}"/>`;
        }
    }));
    return svg + '</svg>';
}

// Fill every <span data-dier="konijn zit volwassen strikje"> and <span data-picto="hart">.
function vullen() {
    document.querySelectorAll('[data-dier]').forEach(el => {
        const [soort, houding, vorm, accessoire, kop, vacht] = el.dataset.dier.split(' ');
        el.innerHTML = dierSvg(soort, houding, vorm, accessoire && accessoire !== '-' ? accessoire : '', kop === 'kop', vacht && vacht !== '-' ? vacht : '');
    });
    document.querySelectorAll('[data-picto]').forEach(el => {
        el.innerHTML = pictogram(el.dataset.picto);
    });
}

document.addEventListener('DOMContentLoaded', vullen);
