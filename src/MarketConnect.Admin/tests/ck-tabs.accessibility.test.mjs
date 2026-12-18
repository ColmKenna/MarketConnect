import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import test from 'node:test';
import {JSDOM} from 'jsdom';

const projectRoot = new URL('../', import.meta.url);

async function readProjectFile(relativePath) {
    return readFile(new URL(relativePath, projectRoot), 'utf8');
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

test('ck-tabs exposes keyboard-focusable panel-content and natural reflow CSS', async () => {
    const dom = await createTabsDom(`
        <ck-tabs id="client-auth-tabs">
            <ck-tab label="Authentication" active><p>Form</p></ck-tab>
            <ck-tab label="URIs"><p>URIs</p></ck-tab>
        </ck-tabs>
    `);

    const tabs = dom.window.document.getElementById('client-auth-tabs');
    const panelContents = Array.from(tabs.shadowRoot.querySelectorAll('.panel-content'));
    assert.equal(panelContents.length, 2);
    for (const content of panelContents) {
        assert.equal(content.getAttribute('tabindex'), '0');
    }

    const styleEl = tabs.shadowRoot.querySelector('style');
    const cssText = styleEl
        ? styleEl.textContent
        : Array.from(tabs.shadowRoot.adoptedStyleSheets || [])
            .flatMap(sheet => Array.from(sheet.cssRules, rule => rule.cssText))
            .join('\n');
    assert.ok(cssText.length > 0, 'Expected shadow DOM styles to be present');
    assert.doesNotMatch(cssText, /height:\s*450px/);
    assert.doesNotMatch(cssText, /overflow-x:\s*overlay/);
    assert.match(cssText, /flex-wrap:\s*wrap/);
    assert.match(cssText, /height:\s*var\(--tab-panel-height,\s*auto\)/);
    assert.match(cssText, /overflow:\s*var\(--tab-panel-overflow,\s*visible\)/);
    assert.match(cssText, /width:\s*100%/);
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
