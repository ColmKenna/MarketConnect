import assert from 'node:assert/strict';
import {readFile} from 'node:fs/promises';
import test from 'node:test';
import {JSDOM} from 'jsdom';

const projectRoot = new URL('../', import.meta.url);

async function readProjectFile(relativePath) {
    return readFile(new URL(relativePath, projectRoot), 'utf8');
}

function createDom(body, url = 'https://admin.test/Admin') {
    return new JSDOM(`<!doctype html><html><body>${body}</body></html>`, {
        url,
        runScripts: 'outside-only'
    });
}

async function executeDomReadyScript(dom, script) {
    const ready = new Promise(resolve => {
        dom.window.document.addEventListener('DOMContentLoaded', resolve, {once: true});
    });

    dom.window.eval(script);
    await ready;
    await new Promise(resolve => dom.window.setTimeout(resolve, 0));
}

test('admin shell persists sidebar state', async () => {
    const script = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom(`<aside id="sidebar"></aside><button id="burger"></button>`);

    await executeDomReadyScript(dom, script);

    dom.window.document.getElementById('burger').click();
    assert.equal(dom.window.document.body.classList.contains('collapsed'), true);
    assert.equal(dom.window.localStorage.getItem('admin_sidebar_collapsed'), 'true');
});

test('admin shell still toggles when localStorage is unavailable', async () => {
    const script = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom('<aside id="sidebar"></aside><button id="burger"></button>');
    Object.defineProperty(dom.window, 'localStorage', {
        configurable: true,
        get() {
            throw new Error('Storage unavailable');
        }
    });

    await executeDomReadyScript(dom, script);
    assert.doesNotThrow(() => dom.window.document.getElementById('burger').click());
    assert.equal(dom.window.document.body.classList.contains('collapsed'), true);
});

test('initializeSidebar returns early when sidebar or burger is absent', async () => {
    const script = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom('<button id="burger"></button>');
    dom.window.localStorage.setItem('admin_sidebar_collapsed', 'true');

    await executeDomReadyScript(dom, script);

    assert.equal(dom.window.document.body.classList.contains('collapsed'), false);
    dom.window.document.getElementById('burger').click();
    assert.equal(dom.window.document.body.classList.contains('collapsed'), false);
});

function setViewportWidth(dom, width) {
    Object.defineProperty(dom.window, 'innerWidth', {
        configurable: true,
        writable: true,
        value: width
    });
    dom.window.dispatchEvent(new dom.window.Event('resize'));
}

const sidebarMarkup = `
    <aside class="sidebar" id="sidebar">
        <nav class="sidebar-scroll">
            <a href="/Admin/Clients" class="nav-item" id="clientsLink" data-tip="Clients">Clients</a>
            <a href="/Admin/Users" class="nav-item" id="usersLink" data-tip="Users">Users</a>
        </nav>
    </aside>
    <button type="button" class="burger" id="burger" aria-controls="sidebar" aria-expanded="true"></button>
`;

test('sidebar syncs aria-expanded and inert across mobile toggle and viewport resizes', async () => {
    const script = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom(sidebarMarkup);
    Object.defineProperty(dom.window, 'innerWidth', {
        configurable: true,
        writable: true,
        value: 768
    });

    await executeDomReadyScript(dom, script);

    const {document} = dom.window;
    const burger = document.getElementById('burger');
    const sidebar = document.getElementById('sidebar');

    assert.equal(burger.getAttribute('aria-expanded'), 'false');
    assert.equal(sidebar.inert, true);
    assert.equal(sidebar.hasAttribute('inert'), true);

    burger.click();
    assert.equal(document.body.classList.contains('collapsed'), true);
    assert.equal(burger.getAttribute('aria-expanded'), 'true');
    assert.equal(sidebar.inert, false);
    assert.equal(sidebar.hasAttribute('inert'), false);

    burger.click();
    assert.equal(document.body.classList.contains('collapsed'), false);
    assert.equal(burger.getAttribute('aria-expanded'), 'false');
    assert.equal(sidebar.inert, true);

    setViewportWidth(dom, 1024);
    assert.equal(burger.getAttribute('aria-expanded'), 'true');
    assert.equal(sidebar.inert, false);
    assert.equal(sidebar.hasAttribute('inert'), false);

    burger.click();
    assert.equal(burger.getAttribute('aria-expanded'), 'false');
    assert.equal(sidebar.inert, false);
});

test('escape closes an open mobile sidebar drawer and returns focus to burger', async () => {
    const script = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom(sidebarMarkup);
    Object.defineProperty(dom.window, 'innerWidth', {
        configurable: true,
        writable: true,
        value: 375
    });

    await executeDomReadyScript(dom, script);

    const {document, KeyboardEvent} = dom.window;
    const burger = document.getElementById('burger');
    const sidebar = document.getElementById('sidebar');
    const clientsLink = document.getElementById('clientsLink');

    burger.click();
    assert.equal(sidebar.inert, false);
    clientsLink.focus();

    document.dispatchEvent(new KeyboardEvent('keydown', {key: 'Escape', bubbles: true}));

    assert.equal(document.body.classList.contains('collapsed'), false);
    assert.equal(burger.getAttribute('aria-expanded'), 'false');
    assert.equal(sidebar.inert, true);
    assert.equal(document.activeElement, burger);
});

test('collapsed sidebar tooltip wires ARIA, stays open when hovered, and dismisses on escape', async () => {
    const script = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom(sidebarMarkup);
    Object.defineProperty(dom.window, 'innerWidth', {
        configurable: true,
        writable: true,
        value: 1280
    });

    await executeDomReadyScript(dom, script);

    const {document, Event, KeyboardEvent} = dom.window;
    const burger = document.getElementById('burger');
    const clientsLink = document.getElementById('clientsLink');
    const tooltip = document.querySelector('.tip');

    assert.ok(tooltip);
    assert.equal(tooltip.getAttribute('role'), 'tooltip');
    assert.ok(tooltip.id);

    burger.click();
    assert.equal(document.body.classList.contains('collapsed'), true);

    clientsLink.dispatchEvent(new Event('mouseenter'));
    assert.equal(tooltip.classList.contains('show'), true);
    assert.equal(tooltip.textContent, 'Clients');
    assert.equal(clientsLink.getAttribute('aria-describedby'), tooltip.id);

    clientsLink.dispatchEvent(new Event('mouseleave'));
    tooltip.dispatchEvent(new Event('mouseenter'));
    await new Promise(resolve => dom.window.setTimeout(resolve, 200));
    assert.equal(tooltip.classList.contains('show'), true);
    assert.equal(clientsLink.getAttribute('aria-describedby'), tooltip.id);

    document.dispatchEvent(new KeyboardEvent('keydown', {key: 'Escape', bubbles: true}));
    assert.equal(tooltip.classList.contains('show'), false);
    assert.equal(clientsLink.hasAttribute('aria-describedby'), false);

    clientsLink.dispatchEvent(new Event('mouseenter'));
    assert.equal(tooltip.classList.contains('show'), true);
    clientsLink.dispatchEvent(new Event('mouseleave'));
    await new Promise(resolve => dom.window.setTimeout(resolve, 200));
    assert.equal(tooltip.classList.contains('show'), false);
    assert.equal(clientsLink.hasAttribute('aria-describedby'), false);
});

const userMenuMarkup = `
    <div class="user-menu" id="userMenu">
        <button id="userBtn" aria-label="Account menu" aria-expanded="false" aria-controls="userMenuDropdown"></button>
        <div class="dropdown" id="userMenuDropdown">
            <button type="submit" class="logout">Sign Out</button>
        </div>
    </div>
    <a href="/Admin/Users" id="outside">Users</a>
`;

async function openUserMenu() {
    const script = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom(userMenuMarkup);

    await executeDomReadyScript(dom, script);

    const {document} = dom.window;
    document.getElementById('userBtn').click();

    assert.equal(document.getElementById('userMenu').classList.contains('open'), true);
    assert.equal(document.getElementById('userBtn').getAttribute('aria-expanded'), 'true');

    return dom;
}

test('user menu toggle keeps aria-expanded in step with the open class', async () => {
    const dom = await openUserMenu();
    const {document} = dom.window;

    document.getElementById('userBtn').click();

    assert.equal(document.getElementById('userMenu').classList.contains('open'), false);
    assert.equal(document.getElementById('userBtn').getAttribute('aria-expanded'), 'false');
});

test('clicking outside the user menu closes it and reports it closed', async () => {
    const dom = await openUserMenu();
    const {document} = dom.window;

    document.getElementById('outside').click();

    assert.equal(document.getElementById('userMenu').classList.contains('open'), false);
    assert.equal(document.getElementById('userBtn').getAttribute('aria-expanded'), 'false');
});

test('clicking inside the open user menu leaves it open', async () => {
    const dom = await openUserMenu();
    const {document} = dom.window;

    document.querySelector('#userMenuDropdown .logout').click();

    assert.equal(document.getElementById('userMenu').classList.contains('open'), true);
    assert.equal(document.getElementById('userBtn').getAttribute('aria-expanded'), 'true');
});

test('escape closes the user menu and returns focus to the toggle', async () => {
    const dom = await openUserMenu();
    const {document, KeyboardEvent} = dom.window;

    document.querySelector('#userMenuDropdown .logout').focus();
    document.dispatchEvent(new KeyboardEvent('keydown', {key: 'Escape', bubbles: true}));

    assert.equal(document.getElementById('userMenu').classList.contains('open'), false);
    assert.equal(document.getElementById('userBtn').getAttribute('aria-expanded'), 'false');
    assert.equal(document.activeElement, document.getElementById('userBtn'));
});

test('escape with the user menu already closed leaves focus where it is', async () => {
    const script = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom(userMenuMarkup);

    await executeDomReadyScript(dom, script);

    const {document, KeyboardEvent} = dom.window;
    const outside = document.getElementById('outside');
    outside.focus();

    document.dispatchEvent(new KeyboardEvent('keydown', {key: 'Escape', bubbles: true}));

    assert.equal(document.getElementById('userBtn').getAttribute('aria-expanded'), 'false');
    assert.equal(document.activeElement, outside);
});

test('admin shell populates scope deletion dialog and closes generic dialogs', async () => {
    const script = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom(`
        <button data-action="delete-scope" data-delete-name="sales.read" data-reference-count="2"></button>
        <dialog id="delete-scope-modal">
            <input id="delete-scope-modal-name-input" />
            <span id="delete-scope-modal-name-text"></span>
            <span id="delete-scope-modal-blocked-name-text"></span>
            <span id="delete-scope-modal-blocked-count"></span>
            <div id="delete-scope-modal-message"></div>
            <div id="delete-scope-modal-blocked-message" hidden></div>
            <button id="delete-scope-modal-confirm"></button>
            <button data-action="close-modal"></button>
        </dialog>
    `);
    const dialog = dom.window.document.querySelector('dialog');
    let opened = false;
    let closed = false;
    dialog.showModal = () => {
        opened = true;
    };
    dialog.close = () => {
        closed = true;
    };

    await executeDomReadyScript(dom, script);
    dom.window.document.querySelector('[data-action="delete-scope"]').click();

    assert.equal(opened, true);
    assert.equal(dom.window.document.getElementById('delete-scope-modal-name-input').value, 'sales.read');
    assert.equal(dom.window.document.getElementById('delete-scope-modal-blocked-count').textContent, '2');
    assert.equal(dom.window.document.getElementById('delete-scope-modal-confirm').disabled, true);

    dom.window.document.querySelector('[data-action="close-modal"]').click();
    assert.equal(closed, true);
});

test('user details tabs update browser history and follow popstate navigation', async () => {
    const tabQueryScript = await readProjectFile('wwwroot/js/tab-query-sync.js');
    const script = await readProjectFile('wwwroot/js/user-details.js');
    const dom = createDom(`
        <ck-tabs id="user-details-tabs">
            <ck-tab data-tab="overview"></ck-tab>
            <ck-tab data-tab="roles"></ck-tab>
            <ck-tab data-tab="claims"></ck-tab>
        </ck-tabs>
    `, 'https://admin.test/Admin/Users/Details/user-1?tab=roles');
    dom.window.customElements.define('ck-tabs', class extends dom.window.HTMLElement {
    });
    const tabs = dom.window.document.getElementById('user-details-tabs');
    let activatedTabIndex = null;
    tabs.activateTab = index => {
        activatedTabIndex = index;
    };

    dom.window.eval(tabQueryScript);
    await executeDomReadyScript(dom, script);
    assert.equal(activatedTabIndex, 1);

    const claimsTab = tabs.querySelector('[data-tab="claims"]');
    tabs.dispatchEvent(new dom.window.CustomEvent('tab-selected', {
        detail: {selectedTab: claimsTab}
    }));
    assert.equal(dom.window.location.search, '?tab=claims');

    dom.window.history.replaceState({}, '', '?tab=roles');
    dom.window.dispatchEvent(new dom.window.PopStateEvent('popstate'));
    assert.equal(activatedTabIndex, 1);
});

test('tab-query-sync normalizes empty, mixed-case, and unknown tab queries with replaceState without adding history entries', async () => {
    const tabQueryScript = await readProjectFile('wwwroot/js/tab-query-sync.js');
    const script = await readProjectFile('wwwroot/js/user-details.js');

    const cases = [
        {url: 'https://admin.test/Admin/Users/Details?id=user-1&tab=', expectedIndex: 0, expectedSearch: '?id=user-1&tab=overview'},
        {url: 'https://admin.test/Admin/Users/Details?id=user-1&tab=ROLES', expectedIndex: 1, expectedSearch: '?id=user-1&tab=roles'},
        {url: 'https://admin.test/Admin/Users/Details?id=user-1&tab=unknown', expectedIndex: 0, expectedSearch: '?id=user-1&tab=overview'}
    ];

    for (const testCase of cases) {
        const dom = createDom(`
            <ck-tabs id="user-details-tabs">
                <ck-tab data-tab="overview"></ck-tab>
                <ck-tab data-tab="roles"></ck-tab>
                <ck-tab data-tab="claims"></ck-tab>
            </ck-tabs>
        `, testCase.url);
        dom.window.customElements.define('ck-tabs', class extends dom.window.HTMLElement {
        });

        const tabs = dom.window.document.getElementById('user-details-tabs');
        let activatedTabIndex = null;
        tabs.activateTab = index => {
            activatedTabIndex = index;
            const selectedTab = tabs.querySelectorAll('ck-tab')[index];
            tabs.dispatchEvent(new dom.window.CustomEvent('tab-selected', {
                detail: {selectedTab}
            }));
        };

        let pushStateCalls = 0;
        let replaceStateCalls = 0;
        const originalPushState = dom.window.history.pushState.bind(dom.window.history);
        const originalReplaceState = dom.window.history.replaceState.bind(dom.window.history);
        dom.window.history.pushState = (...args) => {
            pushStateCalls++;
            return originalPushState(...args);
        };
        dom.window.history.replaceState = (...args) => {
            replaceStateCalls++;
            return originalReplaceState(...args);
        };

        dom.window.eval(tabQueryScript);
        await executeDomReadyScript(dom, script);

        assert.equal(activatedTabIndex, testCase.expectedIndex);
        assert.equal(dom.window.location.search, testCase.expectedSearch);
        assert.equal(pushStateCalls, 0);
        assert.equal(replaceStateCalls, 1);
    }
});

test('API editor modal carries the selected secret id and enforces exact confirmation', async () => {
    const tabQueryScript = await readProjectFile('wwwroot/js/tab-query-sync.js');
    const script = await readProjectFile('wwwroot/js/api-resource-editor.js');
    const dom = createDom(`
        <button data-action="open-modal" data-modal="revoke-dialog" data-secret-id="17"></button>
        <dialog id="revoke-dialog">
            <input id="revoke-secret-id-input" />
            <input class="confirm-input" data-confirm-word="REVOKE" value="stale" />
            <button data-confirm-submit></button>
        </dialog>
    `);
    const dialog = dom.window.document.querySelector('dialog');
    let opened = false;
    dialog.showModal = () => {
        opened = true;
    };

    dom.window.eval(tabQueryScript);
    await executeDomReadyScript(dom, script);
    dom.window.document.querySelector('[data-action="open-modal"]').click();

    const confirmation = dialog.querySelector('.confirm-input');
    const submit = dialog.querySelector('[data-confirm-submit]');
    assert.equal(opened, true);
    assert.equal(dialog.querySelector('#revoke-secret-id-input').value, '17');
    assert.equal(confirmation.value, '');
    assert.equal(submit.disabled, true);

    confirmation.value = 'REVOKE';
    confirmation.dispatchEvent(new dom.window.Event('input', {bubbles: true}));
    assert.equal(submit.disabled, false);
});

test('grant revocation dialog copies the selected grant details', async () => {
    const script = await readProjectFile('wwwroot/js/grant-list.js');
    const dom = createDom(`
        <button data-action="revoke-grant" data-grant-key="grant-1" data-client-name="Sales" data-subject-id="user-1"></button>
        <dialog id="revoke-grant-modal">
            <input id="revoke-grant-modal-key-input" />
            <span id="revoke-grant-modal-key-text"></span>
            <span id="revoke-grant-modal-client-text"></span>
            <span id="revoke-grant-modal-subject-text"></span>
        </dialog>
    `);
    const dialog = dom.window.document.querySelector('dialog');
    let opened = false;
    dialog.showModal = () => {
        opened = true;
    };

    await executeDomReadyScript(dom, script);
    dom.window.document.querySelector('[data-action="revoke-grant"]').click();

    assert.equal(opened, true);
    assert.equal(dom.window.document.getElementById('revoke-grant-modal-key-input').value, 'grant-1');
    assert.equal(dom.window.document.getElementById('revoke-grant-modal-client-text').textContent, 'Sales');
    assert.equal(dom.window.document.getElementById('revoke-grant-modal-subject-text').textContent, 'user-1');
});

test('identity resource dialog blocks deletion for referenced resources', async () => {
    const script = await readProjectFile('wwwroot/js/identity-resource-list.js');
    const dom = createDom(`
        <button data-action="delete-resource" data-delete-name="profile" data-reference-count="3" data-non-editable="false"></button>
        <dialog id="delete-resource-modal">
            <input id="delete-resource-modal-name-input" />
            <div id="delete-resource-modal-message"></div>
            <div id="delete-resource-modal-blocked-message" hidden></div>
            <span id="delete-resource-modal-name-text"></span>
            <span id="delete-resource-modal-blocked-name-text"></span>
            <span id="delete-resource-modal-blocked-count"></span>
            <button id="delete-resource-modal-confirm"></button>
        </dialog>
    `);
    const dialog = dom.window.document.querySelector('dialog');
    dialog.showModal = () => {
    };

    await executeDomReadyScript(dom, script);
    dom.window.document.querySelector('[data-action="delete-resource"]').click();

    assert.equal(dom.window.document.getElementById('delete-resource-modal-name-input').value, 'profile');
    assert.equal(dom.window.document.getElementById('delete-resource-modal-blocked-message').hidden, false);
    assert.equal(dom.window.document.getElementById('delete-resource-modal-message').hidden, true);
    assert.equal(dom.window.document.getElementById('delete-resource-modal-confirm').style.display, 'none');
});

test('identity resource templates populate fields, claims, and model-binding inputs', async () => {
    const script = await readProjectFile('wwwroot/js/identity-resource-create.js');
    const dom = createDom(`
        <form id="create-resource-form">
            <input id="resource-name" />
            <input id="resource-display-name" />
            <textarea id="resource-description"></textarea>
            <input id="Input_UserClaims" />
        </form>
        <button class="preset-card" data-template="email"></button>
        <div id="claims-container"><div id="claims-list"></div><div id="no-claims-message"></div></div>
    `);

    dom.window.eval(script);
    dom.window.applyTemplate('email');

    assert.equal(dom.window.document.getElementById('resource-name').value, 'email');
    assert.equal(dom.window.document.getElementById('resource-display-name').value, 'Email Address');
    assert.equal(dom.window.document.getElementById('claims-list').textContent, 'emailemail_verified');
    assert.deepEqual(
        [...dom.window.document.querySelectorAll('input[name="Input.UserClaims"]')].map(input => input.value),
        ['email', 'email_verified']);

    const card = dom.window.document.querySelector('.preset-card');
    card.click();
    assert.equal(card.classList.contains('active'), true);
});

test('scope deletion dialog switches aria-describedby between blocked and confirm messages', async () => {
    const script = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom(`
        <button id="blocked-btn" data-action="delete-scope" data-delete-name="sales.read" data-reference-count="2"></button>
        <button id="allowed-btn" data-action="delete-scope" data-delete-name="temp.read" data-reference-count="0"></button>
        <dialog id="delete-scope-modal" aria-describedby="delete-scope-modal-message">
            <input id="delete-scope-modal-name-input" />
            <span id="delete-scope-modal-name-text"></span>
            <span id="delete-scope-modal-blocked-name-text"></span>
            <span id="delete-scope-modal-blocked-count"></span>
            <p id="delete-scope-modal-message"></p>
            <p id="delete-scope-modal-blocked-message" hidden></p>
            <button id="delete-scope-modal-confirm"></button>
        </dialog>
    `);
    const dialog = dom.window.document.getElementById('delete-scope-modal');
    dialog.showModal = () => {};

    await executeDomReadyScript(dom, script);

    dom.window.document.getElementById('blocked-btn').click();
    assert.equal(dialog.getAttribute('aria-describedby'), 'delete-scope-modal-blocked-message');

    dom.window.document.getElementById('allowed-btn').click();
    assert.equal(dialog.getAttribute('aria-describedby'), 'delete-scope-modal-message');
});

test('identity resource dialog switches aria-describedby between blocked and confirm messages', async () => {
    const script = await readProjectFile('wwwroot/js/identity-resource-list.js');
    const dom = createDom(`
        <button id="blocked-btn" data-action="delete-resource" data-delete-name="profile" data-reference-count="3" data-non-editable="false"></button>
        <button id="allowed-btn" data-action="delete-resource" data-delete-name="custom" data-reference-count="0" data-non-editable="false"></button>
        <dialog id="delete-resource-modal" aria-describedby="delete-resource-modal-message">
            <input id="delete-resource-modal-name-input" />
            <p id="delete-resource-modal-message"></p>
            <p id="delete-resource-modal-blocked-message" hidden></p>
            <span id="delete-resource-modal-name-text"></span>
            <span id="delete-resource-modal-blocked-name-text"></span>
            <span id="delete-resource-modal-blocked-count"></span>
            <button id="delete-resource-modal-confirm"></button>
        </dialog>
    `);
    const dialog = dom.window.document.getElementById('delete-resource-modal');
    dialog.showModal = () => {};

    await executeDomReadyScript(dom, script);

    dom.window.document.getElementById('blocked-btn').click();
    assert.equal(dialog.getAttribute('aria-describedby'), 'delete-resource-modal-blocked-message');

    dom.window.document.getElementById('allowed-btn').click();
    assert.equal(dialog.getAttribute('aria-describedby'), 'delete-resource-modal-message');
});

test('identity resource template cards sync active class and aria-pressed via syncPresetSelection', async () => {
    const adminScript = await readProjectFile('wwwroot/js/admin.js');
    const createScript = await readProjectFile('wwwroot/js/identity-resource-create.js');
    const dom = createDom(`
        <button id="card-profile" class="preset-card" aria-pressed="false" data-template="profile"></button>
        <button id="card-email" class="preset-card" aria-pressed="false" data-template="email"></button>
    `);

    dom.window.eval(adminScript);
    dom.window.eval(createScript);

    const profileCard = dom.window.document.getElementById('card-profile');
    const emailCard = dom.window.document.getElementById('card-email');

    emailCard.click();
    assert.equal(emailCard.classList.contains('active'), true);
    assert.equal(emailCard.getAttribute('aria-pressed'), 'true');
    assert.equal(profileCard.classList.contains('active'), false);
    assert.equal(profileCard.getAttribute('aria-pressed'), 'false');

    profileCard.click();
    assert.equal(profileCard.classList.contains('active'), true);
    assert.equal(profileCard.getAttribute('aria-pressed'), 'true');
    assert.equal(emailCard.classList.contains('active'), false);
    assert.equal(emailCard.getAttribute('aria-pressed'), 'false');
});

test('announceStatus updates polite and assertive live regions after clearing', async () => {
    const script = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom(`
        <div id="live-status-polite" class="visually-hidden" role="status" aria-live="polite" aria-atomic="true"></div>
        <div id="live-status-assertive" class="visually-hidden" role="alert" aria-live="assertive" aria-atomic="true"></div>
    `);

    await executeDomReadyScript(dom, script);

    const polite = dom.window.document.getElementById('live-status-polite');
    const assertive = dom.window.document.getElementById('live-status-assertive');

    polite.textContent = 'Stale message';
    dom.window.announceStatus('Secret copied to clipboard.', 'polite');
    assert.equal(polite.textContent, '');

    await new Promise(resolve => dom.window.setTimeout(resolve, 60));
    assert.equal(polite.textContent, 'Secret copied to clipboard.');

    dom.window.announceStatus('Review closed.', 'assertive');
    assert.equal(assertive.textContent, '');

    await new Promise(resolve => dom.window.setTimeout(resolve, 60));
    assert.equal(assertive.textContent, 'Review closed.');
});

test('copy buttons fire a single handler across admin.js and api-resource-editor.js and announce politely', async () => {
    const adminScript = await readProjectFile('wwwroot/js/admin.js');
    const tabQueryScript = await readProjectFile('wwwroot/js/tab-query-sync.js');
    const apiEditorScript = await readProjectFile('wwwroot/js/api-resource-editor.js');
    const dom = createDom(`
        <div id="live-status-polite" class="visually-hidden" role="status" aria-live="polite" aria-atomic="true"></div>
        <code id="generated-secret-value">api-secret-123</code>
        <button id="copy-secret-btn" type="button" data-copy-target="generated-secret-value">Copy</button>
    `);

    const copiedValues = [];
    Object.defineProperty(dom.window.navigator, 'clipboard', {
        configurable: true,
        value: {
            writeText(text) {
                copiedValues.push(text);
                return Promise.resolve();
            }
        }
    });

    dom.window.eval(tabQueryScript);
    dom.window.eval(apiEditorScript);
    await executeDomReadyScript(dom, adminScript);

    const copyButton = dom.window.document.getElementById('copy-secret-btn');
    copyButton.click();

    await new Promise(resolve => dom.window.setTimeout(resolve, 60));

    assert.deepEqual(copiedValues, ['api-secret-123']);
    assert.equal(copyButton.textContent, 'Copied!');
    assert.equal(dom.window.document.getElementById('live-status-polite').textContent, 'Secret copied to clipboard.');
});

test('client-presets.js does not define a duplicate copySecretToClipboard handler', async () => {
    const script = await readProjectFile('wwwroot/js/client-presets.js');
    const dom = createDom('');

    dom.window.eval(script);

    assert.equal(typeof dom.window.copySecretToClipboard, 'undefined');
});

test('sidebar-preload.js applies collapsed class before paint and admin.js has no dead preload class references', async () => {
    const preloadScript = await readProjectFile('wwwroot/js/sidebar-preload.js');
    const adminScript = await readProjectFile('wwwroot/js/admin.js');
    assert.equal(adminScript.includes('sidebar-collapsed-preload'), false);

    const dom = createDom('<button id="burger"></button>');
    dom.window.localStorage.setItem('admin_sidebar_collapsed', 'true');
    dom.window.eval(preloadScript);
    assert.equal(dom.window.document.body.classList.contains('collapsed'), true);
});

test('clicking [data-action="close-modal"] with admin.js and client-secrets.js invokes close() once', async () => {
    const adminScript = await readProjectFile('wwwroot/js/admin.js');
    const secretsScript = await readProjectFile('wwwroot/js/client-secrets.js');
    const dom = createDom(`
        <dialog id="revoke-secret-modal">
            <button type="button" data-action="close-modal">Cancel</button>
        </dialog>
    `);
    const modal = dom.window.document.getElementById('revoke-secret-modal');
    let closeCalls = 0;
    modal.close = () => {
        closeCalls += 1;
    };

    dom.window.eval(secretsScript);
    await executeDomReadyScript(dom, adminScript);

    dom.window.document.querySelector('[data-action="close-modal"]').click();
    assert.equal(closeCalls, 1);
});

test('admin.js cancels click when [data-confirm] is declined', async () => {
    const adminScript = await readProjectFile('wwwroot/js/admin.js');
    const dom = createDom('<button id="delete-role" type="submit" data-confirm="Delete role?">Delete</button>');
    let confirmPrompt = null;
    dom.window.confirm = message => {
        confirmPrompt = message;
        return false;
    };

    await executeDomReadyScript(dom, adminScript);

    const button = dom.window.document.getElementById('delete-role');
    const event = new dom.window.MouseEvent('click', {bubbles: true, cancelable: true});
    button.dispatchEvent(event);

    assert.equal(confirmPrompt, 'Delete role?');
    assert.equal(event.defaultPrevented, true);
});

test('user-details.js validates DELETE on delegated submit of [data-confirm-delete-form]', async () => {
    const tabQueryScript = await readProjectFile('wwwroot/js/tab-query-sync.js');
    const script = await readProjectFile('wwwroot/js/user-details.js');
    const dom = createDom(`
        <form id="delete-form" data-confirm-delete-form>
            <input id="deleteConfirmInput" value="NOPE" />
        </form>
    `);
    let alertMessage = null;
    dom.window.alert = message => {
        alertMessage = message;
    };

    dom.window.eval(tabQueryScript);
    await executeDomReadyScript(dom, script);

    const form = dom.window.document.getElementById('delete-form');
    const badSubmit = new dom.window.Event('submit', {bubbles: true, cancelable: true});
    form.dispatchEvent(badSubmit);
    assert.equal(badSubmit.defaultPrevented, true);
    assert.equal(alertMessage, 'You must type DELETE to confirm.');

    dom.window.document.getElementById('deleteConfirmInput').value = 'DELETE';
    const okSubmit = new dom.window.Event('submit', {bubbles: true, cancelable: true});
    form.dispatchEvent(okSubmit);
    assert.equal(okSubmit.defaultPrevented, false);
});
