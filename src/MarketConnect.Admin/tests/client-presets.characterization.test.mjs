import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import test from 'node:test';
import {JSDOM} from 'jsdom';

async function loadClientUriRowsDom(body) {
    const script = await readFile(new URL('../wwwroot/js/client-uri-rows.js', import.meta.url), 'utf8');
    const dom = new JSDOM(`<!doctype html><html><body>${body}</body></html>`, {
        runScripts: 'outside-only'
    });
    dom.window.eval(script);
    return dom;
}

test('addUriRow appends a removable URI input using DOM APIs without inline styles or onclick', async () => {
    const dom = await loadClientUriRowsDom('<div id="redirect-uris"></div>');

    dom.window.addUriRow('redirect-uris', 'Input.RedirectUris', 'https://example.test/signin');

    const rows = dom.window.document.querySelectorAll('#redirect-uris .uri-input-row');
    assert.equal(rows.length, 1);
    assert.equal(rows[0].getAttribute('style'), null);

    const input = rows[0].querySelector('input');
    assert.ok(input);
    assert.equal(input.type, 'url');
    assert.equal(input.name, 'Input.RedirectUris');
    assert.equal(input.placeholder, 'https://example.test/signin');

    const removeBtn = rows[0].querySelector('button');
    assert.ok(removeBtn);
    assert.equal(removeBtn.getAttribute('onclick'), null);
    assert.equal(removeBtn.getAttribute('data-action'), 'remove-uri-row');
});

test('addUriRow describes an added row with the group validation message', async () => {
    const dom = await loadClientUriRowsDom(
        '<span id="redirect-uris-container-error"></span><div id="redirect-uris-container"></div>'
    );

    dom.window.addUriRow('redirect-uris-container', 'Input.RedirectUris', 'https://example.test/signin');

    const input = dom.window.document.querySelector('#redirect-uris-container input');
    assert.equal(input.getAttribute('aria-describedby'), 'redirect-uris-container-error');
});

test('addUriRow omits the description when the group has no message element', async () => {
    const dom = await loadClientUriRowsDom('<div id="redirect-uris-container"></div>');

    dom.window.addUriRow('redirect-uris-container', 'Input.RedirectUris', 'https://example.test/signin');

    const input = dom.window.document.querySelector('#redirect-uris-container input');
    assert.equal(input.hasAttribute('aria-describedby'), false);
});

test('delegated click listeners add and remove URI rows without inline handlers', async () => {
    const dom = await loadClientUriRowsDom(`
        <fieldset>
            <div id="redirect-uris-container"></div>
            <button type="button" class="uri-add-btn"
                    data-action="add-uri-row"
                    data-container-id="redirect-uris-container"
                    data-input-name="Input.RedirectUris"
                    data-placeholder="https://example.test/signin"
                    data-aria-label="Redirect URI">+ Add Redirect URI</button>
        </fieldset>
    `);

    dom.window.document.querySelector('[data-action="add-uri-row"]').click();
    assert.equal(dom.window.document.querySelectorAll('#redirect-uris-container .uri-input-row').length, 1);

    dom.window.document.querySelector('[data-action="remove-uri-row"]').click();
    assert.equal(dom.window.document.querySelectorAll('#redirect-uris-container .uri-input-row').length, 0);
});

test('removeUriRow removes the closest URI row when one exists', async () => {
    const dom = await loadClientUriRowsDom(`
        <div id="redirect-uris-container">
            <div class="uri-input-row">
                <input type="url" />
                <button type="button" data-action="remove-uri-row">&times;</button>
            </div>
        </div>
    `);

    const button = dom.window.document.querySelector('[data-action="remove-uri-row"]');
    dom.window.removeUriRow(button);

    assert.equal(dom.window.document.querySelectorAll('.uri-input-row').length, 0);
});

test('selectPreset reads available presets from application/json script element', async () => {
    const script = await readFile(new URL('../wwwroot/js/client-presets.js', import.meta.url), 'utf8');
    const dom = new JSDOM(`<!doctype html><html><body>
        <script id="available-presets-data" type="application/json">
            [{"id":"m2m","requirePkce":false,"requireClientSecret":true,"grantTypes":["client_credentials"]}]
        </script>
        <input id="selected-preset-input" value="web" />
        <button class="preset-card" data-preset="m2m"></button>
        <input id="input-require-pkce" type="checkbox" checked />
        <input id="input-require-secret" type="checkbox" />
        <input id="grant-auth-code" type="checkbox" checked />
        <input id="grant-client-creds" type="checkbox" />
        <div id="uri-configuration-section"></div>
    </body></html>`, {runScripts: 'outside-only'});

    dom.window.eval(script);
    dom.window.selectPreset('m2m');

    assert.equal(dom.window.document.getElementById('selected-preset-input').value, 'm2m');
    assert.equal(dom.window.document.getElementById('input-require-pkce').checked, false);
    assert.equal(dom.window.document.getElementById('input-require-secret').checked, true);
    assert.equal(dom.window.document.getElementById('grant-auth-code').checked, false);
    assert.equal(dom.window.document.getElementById('grant-client-creds').checked, true);
    assert.equal(dom.window.document.getElementById('uri-configuration-section').style.display, 'none');
    assert.equal(dom.window.document.querySelector('.preset-card').classList.contains('active'), true);
    assert.equal(dom.window.document.querySelector('.preset-card').getAttribute('aria-pressed'), 'true');
});

test('selectPreset syncs aria-pressed across preset cards using admin syncPresetSelection', async () => {
    const adminScript = await readFile(new URL('../wwwroot/js/admin.js', import.meta.url), 'utf8');
    const presetScript = await readFile(new URL('../wwwroot/js/client-presets.js', import.meta.url), 'utf8');
    const dom = new JSDOM(`<!doctype html><html><body>
        <script id="available-presets-data" type="application/json">
            [
                {"id":"web","requirePkce":true,"requireClientSecret":true,"grantTypes":["authorization_code"]},
                {"id":"m2m","requirePkce":false,"requireClientSecret":true,"grantTypes":["client_credentials"]}
            ]
        </script>
        <input id="selected-preset-input" value="web" />
        <button id="preset-web" class="preset-card active" aria-pressed="true" data-preset="web"></button>
        <button id="preset-m2m" class="preset-card" aria-pressed="false" data-preset="m2m"></button>
        <input id="input-require-pkce" type="checkbox" checked />
        <input id="input-require-secret" type="checkbox" checked />
        <input id="grant-auth-code" type="checkbox" checked />
        <input id="grant-client-creds" type="checkbox" />
        <div id="uri-configuration-section"></div>
    </body></html>`, {runScripts: 'outside-only'});

    dom.window.eval(adminScript);
    dom.window.eval(presetScript);
    dom.window.selectPreset('m2m');

    const webCard = dom.window.document.getElementById('preset-web');
    const m2mCard = dom.window.document.getElementById('preset-m2m');
    assert.equal(webCard.classList.contains('active'), false);
    assert.equal(webCard.getAttribute('aria-pressed'), 'false');
    assert.equal(m2mCard.classList.contains('active'), true);
    assert.equal(m2mCard.getAttribute('aria-pressed'), 'true');
});

test('clicking a preset card selects the preset via delegated click listener', async () => {
    const adminScript = await readFile(new URL('../wwwroot/js/admin.js', import.meta.url), 'utf8');
    const presetScript = await readFile(new URL('../wwwroot/js/client-presets.js', import.meta.url), 'utf8');
    const dom = new JSDOM(`<!doctype html><html><body>
        <script id="available-presets-data" type="application/json">
            [
                {"id":"web","requirePkce":true,"requireClientSecret":true,"grantTypes":["authorization_code"]},
                {"id":"m2m","requirePkce":false,"requireClientSecret":true,"grantTypes":["client_credentials"]}
            ]
        </script>
        <input id="selected-preset-input" value="web" />
        <button id="preset-web" class="preset-card active" aria-pressed="true" data-preset="web"></button>
        <button id="preset-m2m" class="preset-card" aria-pressed="false" data-preset="m2m"></button>
        <input id="input-require-pkce" type="checkbox" checked />
        <input id="input-require-secret" type="checkbox" checked />
        <input id="grant-auth-code" type="checkbox" checked />
        <input id="grant-client-creds" type="checkbox" />
        <div id="uri-configuration-section"></div>
    </body></html>`, {runScripts: 'outside-only'});

    dom.window.eval(adminScript);
    dom.window.eval(presetScript);
    dom.window.document.getElementById('preset-m2m').click();

    assert.equal(dom.window.document.getElementById('selected-preset-input').value, 'm2m');
    assert.equal(dom.window.document.getElementById('uri-configuration-section').style.display, 'none');
    assert.equal(dom.window.document.getElementById('preset-m2m').classList.contains('active'), true);
});

