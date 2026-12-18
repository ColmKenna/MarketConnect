import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import test from 'node:test';
import { fileURLToPath } from 'node:url';

const __dirname = path.dirname(fileURLToPath(import.meta.url));
const cssDir = path.resolve(__dirname, '..', 'wwwroot', 'css');

const sharedCss = fs.readFileSync(path.join(cssDir, 'shared.css'), 'utf8');
const adminCss = fs.readFileSync(path.join(cssDir, 'admin.css'), 'utf8');
const publicCss = fs.readFileSync(path.join(cssDir, 'public.css'), 'utf8');

function stripComments(css) {
    return css.replace(/\/\*[\s\S]*?\*\//g, '');
}

function parseRootTokens(css) {
    const clean = stripComments(css);
    const rootMatch = clean.match(/:root\s*\{([\s\S]*?)\}/);
    assert.ok(rootMatch, 'Expected :root block in shared.css');

    const raw = new Map();
    for (const match of rootMatch[1].matchAll(/(--[a-z0-9-]+)\s*:\s*([^;]+);/gi)) {
        raw.set(match[1].trim(), match[2].trim());
    }

    function resolve(value, seen = new Set()) {
        return value.replace(/var\(\s*(--[a-z0-9-]+)\s*(?:,\s*([^)]+))?\)/gi, (_, name, fallback) => {
            if (seen.has(name)) {
                throw new Error(`Circular CSS custom property reference: ${name}`);
            }
            if (raw.has(name)) {
                const nextSeen = new Set(seen);
                nextSeen.add(name);
                return resolve(raw.get(name), nextSeen);
            }
            if (fallback !== undefined) {
                return resolve(fallback.trim(), seen);
            }
            throw new Error(`Undefined CSS custom property: ${name}`);
        });
    }

    const resolved = new Map();
    for (const [k, v] of raw.entries()) {
        resolved.set(k, resolve(v));
    }
    return { raw, resolved, resolve };
}

function getSelectorDeclarations(css, targetSelector) {
    const clean = stripComments(css);
    const decls = new Map();
    const ruleRegex = /([^{}@]+)\{([^{}]+)\}/g;
    for (const match of clean.matchAll(ruleRegex)) {
        const selectors = match[1].split(',').map((s) => s.trim().replace(/\s+/g, ' '));
        if (!selectors.includes(targetSelector)) {
            continue;
        }
        for (const propMatch of match[2].matchAll(/([a-z-]+)\s*:\s*([^;]+);/gi)) {
            decls.set(propMatch[1].trim().toLowerCase(), propMatch[2].trim());
        }
    }
    return decls;
}

function extractHex(value, resolve) {
    const resolved = resolve(value).trim();
    const hexMatch = resolved.match(/#([0-9a-f]{3}|[0-9a-f]{6})\b/i);
    assert.ok(hexMatch, `Expected hex color in "${value}" (resolved: "${resolved}")`);
    let hex = hexMatch[1].toLowerCase();
    if (hex.length === 3) {
        hex = hex.split('').map((c) => c + c).join('');
    }
    return `#${hex}`;
}

function hexToRgb(hex) {
    const h = hex.replace('#', '');
    return [
        parseInt(h.slice(0, 2), 16),
        parseInt(h.slice(2, 4), 16),
        parseInt(h.slice(4, 6), 16),
    ];
}

function relativeLuminance(hex) {
    const [r, g, b] = hexToRgb(hex).map((c) => {
        const s = c / 255;
        return s <= 0.04045 ? s / 12.92 : ((s + 0.055) / 1.055) ** 2.4;
    });
    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}

function contrastRatio(hex1, hex2) {
    const l1 = relativeLuminance(hex1);
    const l2 = relativeLuminance(hex2);
    const lighter = Math.max(l1, l2);
    const darker = Math.min(l1, l2);
    return (lighter + 0.05) / (darker + 0.05);
}

const tokens = parseRootTokens(sharedCss);

test('surface-specific muted text tokens and decorative/control border tokens are split in shared.css', () => {
    assert.ok(tokens.raw.has('--text-dim-on-dark'), 'Missing --text-dim-on-dark token');
    assert.ok(tokens.raw.has('--text-dim-on-light'), 'Missing --text-dim-on-light token');
    assert.ok(tokens.raw.has('--border-control'), 'Missing --border-control token');
    assert.equal(tokens.resolved.get('--border').toLowerCase(), '#e6e8eb', '--border must remain unchanged for decorative dividers');

    const sidebarBg = extractHex(tokens.resolved.get('--sidebar-bg'), tokens.resolve);
    const dimOnDark = extractHex(tokens.resolved.get('--text-dim-on-dark'), tokens.resolve);
    const dimOnLight = extractHex(tokens.resolved.get('--text-dim-on-light'), tokens.resolve);

    assert.ok(contrastRatio(dimOnDark, sidebarBg) >= 4.5, '--text-dim-on-dark must be >= 4.5:1 on --sidebar-bg');
    for (const bg of ['#ffffff', '#fafbfc', '#f5f6f8']) {
        assert.ok(
            contrastRatio(dimOnLight, bg) >= 4.5,
            `--text-dim-on-light (${dimOnLight}) must be >= 4.5:1 on ${bg}`,
        );
    }

    const disabledDecls = getSelectorDeclarations(sharedCss, '.form-control:disabled');
    assert.equal(extractHex(disabledDecls.get('color'), tokens.resolve), '#8b9096', 'Disabled control text color must remain unchanged');
});

test('ck-tabs default, hover, active, and pressed tab labels meet WCAG 2.2 AA (>= 4.5:1)', () => {
    assert.equal(tokens.raw.get('--tab-text'), 'var(--text-dim-on-light)');

    const tabBg = extractHex(tokens.resolved.get('--tab-bg'), tokens.resolve);
    const tabHoverBg = extractHex(tokens.resolved.get('--tab-hover-bg'), tokens.resolve);
    const tabText = extractHex(tokens.resolved.get('--tab-text'), tokens.resolve);
    const primaryColor = extractHex(tokens.resolved.get('--primary-color'), tokens.resolve);
    const primaryHover = extractHex(tokens.resolved.get('--primary-hover'), tokens.resolve);
    const textLight = extractHex(tokens.resolved.get('--text-light'), tokens.resolve);

    assert.ok(contrastRatio(tabText, tabBg) >= 4.5, 'ck-tabs default tab text must be >= 4.5:1');
    assert.ok(contrastRatio(tabText, tabHoverBg) >= 4.5, 'ck-tabs hover tab text must be >= 4.5:1');
    assert.ok(contrastRatio(textLight, primaryColor) >= 4.5, 'ck-tabs :active tab text must be >= 4.5:1 against --primary-color');
    assert.ok(contrastRatio(textLight, primaryHover) >= 4.5, 'ck-tabs .active tab text must be >= 4.5:1 against --primary-hover');
});

test('all previously failing non-exempt text pairs across shared.css, admin.css, and public.css meet >= 4.5:1', () => {
    const sidebarBg = extractHex(tokens.resolved.get('--sidebar-bg'), tokens.resolve);
    const bg = extractHex(tokens.resolved.get('--bg'), tokens.resolve);

    const textChecks = [
        { name: '.brand-text .brand-sub', css: adminCss, selector: '.brand-text .brand-sub', bg: sidebarBg },
        { name: '.section-label', css: adminCss, selector: '.section-label', bg: sidebarBg },
        { name: '.responsive-table th', css: adminCss, selector: '.responsive-table th', bg: '#fafbfc' },
        { name: '.empty-state', css: adminCss, selector: '.empty-state', bg },
        { name: '.field-label', css: adminCss, selector: '.field-label', bg },
        { name: '.form-text', css: adminCss, selector: '.form-text', bg },
        { name: '.btn-tertiary', css: adminCss, selector: '.btn-tertiary', bg },
        { name: '.badge-reserved', css: adminCss, selector: '.badge-reserved', bg: extractHex(tokens.resolved.get('--danger-soft'), tokens.resolve) },
        { name: '.badge-success', css: adminCss, selector: '.badge-success', bg: '#e6f4ea' },
        { name: '.badge-primary', css: adminCss, selector: '.badge-primary', bg: '#e8f0fe' },
        { name: '.card-badge', css: adminCss, selector: '.card-badge', useOwnBg: true },
        { name: 'locked .scope-chip', css: adminCss, selector: '.scope-chip-container[data-claim-locked="true"] .scope-chip', bg: '#f5f6f8' },
        { name: 'active .preset-desc', css: adminCss, selector: '.preset-desc', bg: '#eef2f5' },
        { name: '.dropdown .logout:hover', css: adminCss, selector: '.dropdown .logout', bg: '#fdf0ef' },
        { name: '.alert-danger', css: adminCss, selector: '.alert-danger', bg: extractHex(tokens.resolved.get('--danger-soft'), tokens.resolve) },
        { name: '.btn-login', css: adminCss, selector: '.btn-login', useOwnBg: true },
        { name: '.avatar', css: adminCss, selector: '.avatar', bg: extractHex(tokens.resolved.get('--accent'), tokens.resolve) },
        { name: '.auth-brand-sub', css: publicCss, selector: '.auth-brand-sub', bg },
        { name: '.auth-footer-text', css: publicCss, selector: '.auth-footer-text', bg },
    ];

    for (const check of textChecks) {
        const decls = getSelectorDeclarations(check.css, check.selector);
        const fgHex = extractHex(decls.get('color'), tokens.resolve);
        const bgHex = check.useOwnBg
            ? extractHex(decls.get('background'), tokens.resolve)
            : check.bg;
        const ratio = contrastRatio(fgHex, bgHex);
        assert.ok(
            ratio >= 4.5,
            `${check.name}: ${fgHex} on ${bgHex} measured ${ratio.toFixed(2)}:1 (expected >= 4.5:1)`,
        );
    }

    // Locked scope-chip must not reduce opacity below readable contrast
    const lockedDecls = getSelectorDeclarations(adminCss, '.scope-chip-container[data-claim-locked="true"] .scope-chip');
    assert.equal(lockedDecls.get('opacity'), undefined, 'Locked .scope-chip should use color token rather than low opacity');
});

test('all 6 interactive control borders meet WCAG 2.2 SC 1.4.11 (>= 3.0:1)', () => {
    const bg = extractHex(tokens.resolved.get('--bg'), tokens.resolve);
    const borderChecks = [
        { name: '.btn-secondary', css: sharedCss, selector: '.btn-secondary', requireToken: true },
        { name: '.form-control', css: sharedCss, selector: '.form-control', requireToken: true },
        { name: '.pagination-btn', css: adminCss, selector: '.pagination-btn', requireToken: true },
        { name: '.preset-card', css: adminCss, selector: '.preset-card', requireToken: true },
        { name: '.scope-checkbox', css: adminCss, selector: '.scope-checkbox', requireToken: true },
        { name: '.btn-danger-outline', css: adminCss, selector: '.btn-danger-outline', requireToken: false },
    ];

    for (const check of borderChecks) {
        const decls = getSelectorDeclarations(check.css, check.selector);
        const borderVal = decls.get('border');
        assert.ok(borderVal, `Expected border declaration on ${check.name}`);
        if (check.requireToken) {
            assert.match(borderVal, /var\(--border-control\)/, `${check.name} should use var(--border-control)`);
        }
        const borderHex = extractHex(borderVal, tokens.resolve);
        const ratio = contrastRatio(borderHex, bg);
        assert.ok(
            ratio >= 3.0,
            `${check.name} border ${borderHex} on ${bg} measured ${ratio.toFixed(2)}:1 (expected >= 3.0:1)`,
        );
    }
});

test('keyboard :focus-visible outlines on .burger, .nav-item, and buttons meet >= 3.0:1', () => {
    const burgerDecls = getSelectorDeclarations(adminCss, '.burger:focus-visible');
    const burgerOutline = extractHex(burgerDecls.get('outline'), tokens.resolve);
    assert.ok(contrastRatio(burgerOutline, '#ffffff') >= 3.0, '.burger:focus-visible outline must be >= 3.0:1 on #ffffff');
    assert.ok(contrastRatio(burgerOutline, '#f1f3f5') >= 3.0, '.burger:focus-visible outline must be >= 3.0:1 on #f1f3f5');

    const navDecls = getSelectorDeclarations(adminCss, '.nav-item:focus-visible');
    const navOutline = extractHex(navDecls.get('outline'), tokens.resolve);
    const sidebarBg = extractHex(tokens.resolved.get('--sidebar-bg'), tokens.resolve);
    const panelHover = extractHex(tokens.resolved.get('--panel-hover'), tokens.resolve);
    assert.ok(contrastRatio(navOutline, sidebarBg) >= 3.0, '.nav-item:focus-visible outline must be >= 3.0:1 on --sidebar-bg');
    assert.ok(contrastRatio(navOutline, panelHover) >= 3.0, '.nav-item:focus-visible outline must be >= 3.0:1 on --panel-hover');

    const btnDecls = getSelectorDeclarations(sharedCss, '.btn-primary:focus-visible');
    const btnOutline = extractHex(btnDecls.get('outline'), tokens.resolve);
    assert.ok(contrastRatio(btnOutline, '#ffffff') >= 3.0, 'Shared button :focus-visible outline must be >= 3.0:1 on #ffffff');
});
