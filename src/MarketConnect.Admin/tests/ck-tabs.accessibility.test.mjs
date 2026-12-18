import assert from 'node:assert/strict';
import {readdir, readFile} from 'node:fs/promises';
import path from 'node:path';
import test from 'node:test';
import {fileURLToPath} from 'node:url';
import {JSDOM} from 'jsdom';

const projectRoot = new URL('../', import.meta.url);

async function readProjectFile(relativePath) {
    return readFile(new URL(relativePath, projectRoot), 'utf8');
}

function getShadowCssText(tabs) {
    const styleEl = tabs.shadowRoot.querySelector('style');
    return styleEl
        ? styleEl.textContent
        : Array.from(tabs.shadowRoot.adoptedStyleSheets || [])
            .flatMap(sheet => Array.from(sheet.cssRules, rule => rule.cssText))
            .join('\n');
}

async function collectCshtmlFiles(dirUrl) {
    const dirPath = fileURLToPath(dirUrl);
    const entries = await readdir(dirPath, {withFileTypes: true});
    const files = [];
    for (const entry of entries) {
        const fullPath = path.join(dirPath, entry.name);
        if (entry.isDirectory()) {
            files.push(...await collectCshtmlFiles(new URL(`${entry.name}/`, dirUrl)));
        } else if (entry.name.endsWith('.cshtml')) {
            files.push(fullPath);
        }
    }
    return files;
}

async function createTabsDom(markup) {
    const source = await readProjectFile('wwwroot/lib/ck-tabs-webcomponent/index.esm.js');
    const executableSource = source.replace(/export\s*\{[^}]*\};?/g, '');
    const dom = new JSDOM(`<!doctype html><html><body>${markup}</body></html>`, {
        url: 'https://admin.test/Admin/Apis/Editor',
        runScripts: 'outside-only'
    });

    dom.window.eval(executableSource);
    return dom;
}

test('ck-tabs renders role="tablist" and forwards host aria-label', async () => {
    const dom = await createTabsDom(`
        <ck-tabs id="api-resource-editor-tabs" aria-label="API resource editor tabs">
            <ck-tab label="Basics" active><p>Basics form</p></ck-tab>
            <ck-tab label="Secrets"><p>Secrets form</p></ck-tab>
            <ck-tab label="Scopes"><p>Scopes form</p></ck-tab>
        </ck-tabs>
    `);

    const tabs = dom.window.document.getElementById('api-resource-editor-tabs');
    const tablist = tabs.shadowRoot.querySelector('.tab-headings');

    assert.ok(tablist);
    assert.equal(tablist.getAttribute('role'), 'tablist');
    assert.equal(tablist.getAttribute('aria-label'), 'API resource editor tabs');

    tabs.setAttribute('aria-label', 'Updated editor tabs');
    assert.equal(tablist.getAttribute('aria-label'), 'Updated editor tabs');

    tabs.removeAttribute('aria-label');
    assert.equal(tablist.hasAttribute('aria-label'), false);
});

test('ck-tabs sets roving tabindex on initial render and after click or keyboard navigation', async () => {
    const dom = await createTabsDom(`
        <ck-tabs id="user-details-tabs" aria-label="User detail workspace tabs">
            <ck-tab label="Overview"><p>Overview</p></ck-tab>
            <ck-tab label="Roles" active><p>Roles</p></ck-tab>
            <ck-tab label="Claims"><p>Claims</p></ck-tab>
        </ck-tabs>
    `);

    const tabs = dom.window.document.getElementById('user-details-tabs');
    const getButtons = () => Array.from(tabs.shadowRoot.querySelectorAll('.tab-heading'));

    assert.deepEqual(getButtons().map(b => b.getAttribute('tabindex')), ['-1', '0', '-1']);
    assert.deepEqual(getButtons().map(b => b.getAttribute('aria-selected')), ['false', 'true', 'false']);

    // ArrowRight moves to Claims (index 2)
    getButtons()[1].dispatchEvent(new dom.window.KeyboardEvent('keydown', {key: 'ArrowRight', bubbles: true}));
    assert.deepEqual(getButtons().map(b => b.getAttribute('tabindex')), ['-1', '-1', '0']);
    assert.deepEqual(getButtons().map(b => b.getAttribute('aria-selected')), ['false', 'false', 'true']);

    // ArrowRight wraps to Overview (index 0)
    getButtons()[2].dispatchEvent(new dom.window.KeyboardEvent('keydown', {key: 'ArrowRight', bubbles: true}));
    assert.deepEqual(getButtons().map(b => b.getAttribute('tabindex')), ['0', '-1', '-1']);

    // End moves to last tab (index 2)
    getButtons()[0].dispatchEvent(new dom.window.KeyboardEvent('keydown', {key: 'End', bubbles: true}));
    assert.deepEqual(getButtons().map(b => b.getAttribute('tabindex')), ['-1', '-1', '0']);

    // Home moves to first tab (index 0)
    getButtons()[2].dispatchEvent(new dom.window.KeyboardEvent('keydown', {key: 'Home', bubbles: true}));
    assert.deepEqual(getButtons().map(b => b.getAttribute('tabindex')), ['0', '-1', '-1']);

    // ArrowLeft wraps to last tab (index 2)
    getButtons()[0].dispatchEvent(new dom.window.KeyboardEvent('keydown', {key: 'ArrowLeft', bubbles: true}));
    assert.deepEqual(getButtons().map(b => b.getAttribute('tabindex')), ['-1', '-1', '0']);

    // Click moves to Roles (index 1)
    getButtons()[1].click();
    assert.deepEqual(getButtons().map(b => b.getAttribute('tabindex')), ['-1', '0', '-1']);
    assert.deepEqual(getButtons().map(b => b.getAttribute('aria-selected')), ['false', 'true', 'false']);
});

test('ck-tabs omits unconditional tabindex="0" on .panel-content and keeps focus order direct for interactive panels', async () => {
    const dom = await createTabsDom(`
        <ck-tabs id="client-auth-tabs" aria-label="Client authentication tabs" mobile-breakpoint="768px">
            <ck-tab label="Authentication" active>
                <label><input type="checkbox" id="pkce"> Require PKCE</label>
            </ck-tab>
            <ck-tab label="Static Notice">
                <p>No interactive controls here.</p>
            </ck-tab>
        </ck-tabs>
    `);

    const tabs = dom.window.document.getElementById('client-auth-tabs');
    const panels = Array.from(tabs.shadowRoot.querySelectorAll('.panel'));
    const panelContents = Array.from(tabs.shadowRoot.querySelectorAll('.panel-content'));
    assert.equal(panels.length, 2);
    assert.equal(panelContents.length, 2);

    // .panel-content must never receive an unconditional tabindex="0" focus stop
    for (const content of panelContents) {
        assert.equal(content.hasAttribute('tabindex'), false);
    }

    // Panel with interactive controls must not introduce an intermediate wrapper focus stop
    assert.equal(panels[0].hasAttribute('tabindex'), false);

    // Static panel without focusable descendants makes role="tabpanel" focusable
    assert.equal(panels[1].getAttribute('role'), 'tabpanel');
    assert.equal(panels[1].getAttribute('tabindex'), '0');

    // Shadow parts are exposed for external styling hooks
    assert.equal(tabs.shadowRoot.querySelector('.tab-headings').getAttribute('part'), 'tab-headings');
    const buttons = Array.from(tabs.shadowRoot.querySelectorAll('.tab-heading'));
    assert.equal(buttons[0].getAttribute('part'), 'tab-heading tab-heading-active');
    assert.equal(buttons[1].getAttribute('part'), 'tab-heading');
    assert.equal(panels[0].getAttribute('part'), 'panel');
    assert.equal(panelContents[0].getAttribute('part'), 'panel-content');

    // Switching tabs updates active part hook
    buttons[1].click();
    assert.equal(buttons[0].getAttribute('part'), 'tab-heading');
    assert.equal(buttons[1].getAttribute('part'), 'tab-heading tab-heading-active');
});

test('ck-tabs supports responsive padding custom properties, natural reflow CSS, and mobile-breakpoint', async () => {
    const dom = await createTabsDom(`
        <ck-tabs id="default-tabs" aria-label="Default breakpoint tabs">
            <ck-tab label="One" active><button type="button">Action</button></ck-tab>
        </ck-tabs>
        <ck-tabs id="admin-tabs" aria-label="Admin breakpoint tabs" mobile-breakpoint="768px">
            <ck-tab label="One" active><button type="button">Action</button></ck-tab>
        </ck-tabs>
        <ck-tabs id="invalid-tabs" aria-label="Invalid breakpoint tabs" mobile-breakpoint="bad-value">
            <ck-tab label="One" active><button type="button">Action</button></ck-tab>
        </ck-tabs>
    `);

    const defaultTabs = dom.window.document.getElementById('default-tabs');
    const adminTabs = dom.window.document.getElementById('admin-tabs');
    const invalidTabs = dom.window.document.getElementById('invalid-tabs');

    const defaultCss = getShadowCssText(defaultTabs);
    assert.ok(defaultCss.length > 0, 'Expected shadow DOM styles to be present');
    assert.doesNotMatch(defaultCss, /height:\s*450px/);
    assert.doesNotMatch(defaultCss, /overflow-x:\s*overlay/);
    assert.match(defaultCss, /flex-wrap:\s*wrap/);
    assert.match(defaultCss, /height:\s*var\(--tab-panel-height,\s*auto\)/);
    assert.match(defaultCss, /overflow:\s*var\(--tab-panel-overflow,\s*visible\)/);
    assert.match(defaultCss, /width:\s*100%/);
    assert.match(defaultCss, /padding:\s*var\(--tab-heading-padding,\s*20px 30px\)/);
    assert.match(defaultCss, /padding:\s*var\(--tab-panel-padding,\s*20px 30px 30px\)/);
    assert.match(defaultCss, /@media\s*\(max-width:\s*600px\)/);

    const adminCss = getShadowCssText(adminTabs);
    assert.match(adminCss, /@media\s*\(max-width:\s*768px\)/);

    // Dynamic updates to mobile-breakpoint refresh the shadow stylesheet
    adminTabs.setAttribute('mobile-breakpoint', '900px');
    assert.match(getShadowCssText(adminTabs), /@media\s*\(max-width:\s*900px\)/);

    // Invalid breakpoint values safely fall back to 600px
    assert.match(getShadowCssText(invalidTabs), /@media\s*\(max-width:\s*600px\)/);
});

test('every Admin Razor page using ck-tabs specifies non-empty aria-label and mobile-breakpoint="768px"', async () => {
    const pages = await collectCshtmlFiles(new URL('Pages/Admin/', projectRoot));
    let tabsCount = 0;

    for (const pagePath of pages) {
        const markup = await readFile(pagePath, 'utf8');
        const matches = [...markup.matchAll(/<ck-tabs\b([^>]*)>/g)];
        for (const match of matches) {
            tabsCount++;
            const attrs = match[1];
            const relPath = path.relative(fileURLToPath(projectRoot), pagePath);
            const labelMatch = attrs.match(/\baria-label="([^"]+)"/);
            assert.ok(labelMatch && labelMatch[1].trim().length > 0,
                `${relPath} must declare a non-empty aria-label on <ck-tabs>`);
            const bpMatch = attrs.match(/\bmobile-breakpoint="([^"]+)"/);
            assert.equal(bpMatch?.[1], '768px',
                `${relPath} must declare mobile-breakpoint="768px" on <ck-tabs>`);
        }
    }

    assert.equal(tabsCount, 6, 'expected all six tabbed Admin pages to use <ck-tabs>');
});

test('admin.css sets compact mobile ck-tabs padding at 768px and Users/Details.cshtml omits duplicate .panel-padded', async () => {
    const adminCss = await readProjectFile('wwwroot/css/admin.css');
    const mobileBlockMatch = adminCss.match(/@media\s*\(max-width:\s*768px\)\s*\{[\s\S]*?\n\}/);
    assert.ok(mobileBlockMatch, 'expected @media (max-width: 768px) block in admin.css');
    assert.match(mobileBlockMatch[0], /--tab-heading-padding:/);
    assert.match(mobileBlockMatch[0], /--tab-panel-padding:/);

    const userDetails = await readProjectFile('Pages/Admin/Users/Details.cshtml');
    for (const id of ['tab-panel-overview', 'tab-panel-roles', 'tab-panel-claims', 'tab-panel-access', 'tab-panel-danger']) {
        const divMatch = userDetails.match(new RegExp(`<div\\b[^>]*\\bid="${id}"[^>]*>`));
        assert.ok(divMatch, `expected #${id} container in Users/Details.cshtml`);
        assert.doesNotMatch(divMatch[0], /\bpanel-padded\b/, `#${id} must not apply duplicate .panel-padded spacing`);
    }
    assert.match(userDetails, /class="[^"]*\bpanel-danger\b[^"]*"\s+id="tab-panel-danger"/);
});

test('admin.js does not inject height-equalization styles into ck-tabs shadow DOM', async () => {
    const adminScript = await readProjectFile('wwwroot/js/admin.js');
    const dom = await createTabsDom(`
        <ck-tabs id="api-resource-editor-tabs" class="api-resource-editor-tabs" aria-label="API resource editor tabs">
            <ck-tab label="Basics" active><p>Basics</p></ck-tab>
            <ck-tab label="Secrets"><p>Secrets</p></ck-tab>
        </ck-tabs>
    `);

    const ready = new Promise(resolve => {
        dom.window.document.addEventListener('DOMContentLoaded', resolve, {once: true});
    });
    dom.window.eval(adminScript);
    // jsdom may already have fired DOMContentLoaded by now, so dispatch it to run admin.js initialisation.
    dom.window.document.dispatchEvent(new dom.window.Event('DOMContentLoaded'));
    await ready;
    await new Promise(resolve => dom.window.setTimeout(resolve, 0));

    const tabs = dom.window.document.getElementById('api-resource-editor-tabs');
    assert.equal(tabs.shadowRoot.querySelector('[data-panel-height-fix]'), null);
    for (const panel of tabs.shadowRoot.querySelectorAll('.panel')) {
        assert.equal(panel.style.minHeight, '');
    }
});
