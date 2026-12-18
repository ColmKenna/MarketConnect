import assert from 'node:assert/strict';
import {readdir, readFile} from 'node:fs/promises';
import path from 'node:path';
import {fileURLToPath} from 'node:url';
import test from 'node:test';
import {JSDOM} from 'jsdom';

const projectRoot = new URL('../', import.meta.url);

async function readProjectFile(relativePath) {
    return readFile(new URL(relativePath, projectRoot), 'utf8');
}

async function loadTableDom(body) {
    const rawModule = await readProjectFile('wwwroot/lib/ck-responsive-table-webcomponent/index.esm.js');
    // Strip ES module export so the script can execute inside JSDOM's window context.
    const executableScript = rawModule.replace(/export\s*\{[^}]*\};?/g, '');

    const dom = new JSDOM(`<!doctype html><html><head></head><body>${body}</body></html>`, {
        url: 'https://admin.test/Admin/Grants',
        runScripts: 'outside-only'
    });

    dom.window.eval(executableScript);
    return dom;
}

const sampleTableMarkup = `
    <ck-responsive-table mobile-breakpoint="768px" caption="Persisted grants">
        <ck-responsive-thead>
            <ck-responsive-col-head>Client</ck-responsive-col-head>
            <ck-responsive-col-head>Subject</ck-responsive-col-head>
            <ck-responsive-col-head>Expires</ck-responsive-col-head>
        </ck-responsive-thead>
        <ck-responsive-tbody>
            <ck-responsive-row>
                <ck-responsive-col>Web App</ck-responsive-col>
                <ck-responsive-col>user-101</ck-responsive-col>
                <ck-responsive-col><span class="status-badge enabled">Active — in 6 days</span></ck-responsive-col>
            </ck-responsive-row>
        </ck-responsive-tbody>
    </ck-responsive-table>
`;

test('ck-responsive-table renders th scope="col", explicit ARIA table roles, and caption', async () => {
    const dom = await loadTableDom(sampleTableMarkup);
    const {document} = dom.window;

    const table = document.querySelector('table');
    assert.ok(table, 'expected <ck-responsive-table> to upgrade to <table>');
    assert.equal(table.getAttribute('role'), 'table');
    assert.equal(table.hasAttribute('caption'), false, 'caption attribute should not leak onto <table>');

    const caption = table.firstElementChild;
    assert.equal(caption?.tagName, 'CAPTION');
    assert.equal(caption?.textContent, 'Persisted grants');

    const thead = table.querySelector('thead');
    assert.ok(thead);
    assert.equal(thead.getAttribute('role'), 'rowgroup');

    const tbody = table.querySelector('tbody');
    assert.ok(tbody);
    assert.equal(tbody.getAttribute('role'), 'rowgroup');

    const rows = Array.from(table.querySelectorAll('tr'));
    assert.equal(rows.length, 2);
    for (const row of rows) {
        assert.equal(row.getAttribute('role'), 'row');
    }

    const headers = Array.from(table.querySelectorAll('th'));
    assert.equal(headers.length, 3);
    for (const th of headers) {
        assert.equal(th.getAttribute('scope'), 'col');
        assert.equal(th.getAttribute('role'), 'columnheader');
    }

    const cells = Array.from(table.querySelectorAll('td'));
    assert.equal(cells.length, 3);
    for (const td of cells) {
        assert.equal(td.getAttribute('role'), 'cell');
    }
});

test('ck-responsive-table hides duplicated small-screen labels from AT and visually hides mobile thead', async () => {
    const dom = await loadTableDom(sampleTableMarkup);
    const {document} = dom.window;

    const smallScreenLabels = Array.from(document.querySelectorAll('td span.small-screen-only'));
    assert.equal(smallScreenLabels.length, 3);
    for (const label of smallScreenLabels) {
        assert.equal(label.getAttribute('aria-hidden'), 'true');
    }

    const adoptedCss = Array.from(document.adoptedStyleSheets || [])
        .map(sheet => Array.from(sheet.cssRules || []).map(rule => rule.cssText).join('\n'))
        .join('\n');
    const styleTagCss = Array.from(document.head.querySelectorAll('style'))
        .map(style => style.textContent)
        .join('\n');
    const injectedStyles = `${adoptedCss}\n${styleTagCss}`;

    assert.equal(/thead\s*\{[^}]*display\s*:\s*none/i.test(injectedStyles), false,
        'mobile thead must not use display: none');
    assert.match(injectedStyles, /thead\s*\{[^}]*position:\s*absolute/i);
    assert.match(injectedStyles, /thead\s*\{[^}]*clip:\s*rect\(0(px)?,\s*0(px)?,\s*0(px)?,\s*0(px)?\)/i);
    assert.match(injectedStyles, /thead\s*\{[^}]*overflow:\s*hidden/i);
});

test('ck-responsive-table omits caption element when caption attribute is absent or blank', async () => {
    const dom = await loadTableDom(`
        <ck-responsive-table mobile-breakpoint="768px" caption="   ">
            <ck-responsive-thead>
                <ck-responsive-col-head>Name</ck-responsive-col-head>
            </ck-responsive-thead>
            <ck-responsive-tbody>
                <ck-responsive-row>
                    <ck-responsive-col>Item</ck-responsive-col>
                </ck-responsive-row>
            </ck-responsive-tbody>
        </ck-responsive-table>
    `);

    const table = dom.window.document.querySelector('table');
    assert.ok(table);
    assert.equal(table.querySelector('caption'), null);
    assert.equal(table.hasAttribute('caption'), false);
});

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

test('every Admin Razor page using ck-responsive-table provides a non-empty caption', async () => {
    const pages = await collectCshtmlFiles(new URL('Pages/Admin/', projectRoot));
    let tableCount = 0;

    for (const pagePath of pages) {
        const markup = await readFile(pagePath, 'utf8');
        const matches = [...markup.matchAll(/<ck-responsive-table\b([^>]*)>/g)];
        for (const match of matches) {
            tableCount++;
            const attrs = match[1];
            const captionMatch = attrs.match(/\bcaption="([^"]+)"/);
            assert.ok(captionMatch && captionMatch[1].trim().length > 0,
                `${path.relative(fileURLToPath(projectRoot), pagePath)} must declare a non-empty caption on <ck-responsive-table>`);
        }
    }

    assert.equal(tableCount, 11, 'expected all eleven Admin table views to use <ck-responsive-table>');
});

test('package.json postinstall does not overwrite the patched ck-responsive-table bundle', async () => {
    const pkg = JSON.parse(await readProjectFile('package.json'));
    const postinstall = pkg.scripts?.postinstall || '';
    assert.equal(postinstall.includes('copy-ck-responsive-table'), false,
        'postinstall must not overwrite wwwroot/lib/ck-responsive-table-webcomponent/index.esm.js');
});
