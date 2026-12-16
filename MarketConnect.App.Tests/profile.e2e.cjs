// Run against disposable development hosts with registration enabled.
// node profile.e2e.cjs <member URL> <Mailpit URL> with playwright-core and Chromium installed.
const { chromium } = require('playwright-core');
const assert = require('node:assert/strict');
const [app, mail] = process.argv.slice(2);
const password = 'Example!56Test';
const run = Date.now();

async function register(page, name, alias) {
    const email = alias + run + '@example.test';
    await page.goto(app);
    await page.getByText('Create an account', {exact:true}).click();
    for (const [field, value] of Object.entries({
        FullName: name, ProfileName: alias, Email: email, Password: password, ConfirmPassword: password
    })) await page.fill('#Input_' + field, value);
    await page.check('#Input_PrivacyConsent');
    await page.check('#Input_IsAdult');
    await page.getByRole('button', {name:'Register'}).click();
    await page.getByText('Check your email for next steps.').waitFor();
    for (let i = 0; i < 40; i++) {
        const inbox = await (await fetch(mail + '/api/v1/messages')).json();
        const item = inbox.messages.find(m => m.To[0].Address === email);
        if (item) {
            const message = await (await fetch(mail + '/api/v1/message/' + item.ID)).json();
            await page.goto(message.Text.match(/https:\/\/localhost:\d+\/Account\/ConfirmEmail\?code=\S+/)[0]);
            await page.getByText('Your email address has been confirmed.').waitFor();
            return email;
        }
        await page.waitForTimeout(500);
    }
    throw Error('Confirmation mail missing');
}

async function login(page, email, target) {
    await page.goto(target);
    await page.fill('#Email', email);
    await page.fill('#Password', password);
    await page.getByRole('button', {name:'Sign in', exact:true}).click();
    await page.waitForURL(target + (target === app ? '/' : ''));
}

async function checkReader(page, email) {
    const response = await page.reload();
    assert.match(response.headers()['cache-control'], /no-store/);
    const html = await response.text();
    assert.match(html, /GardenSarah/);
    assert.match(html, /Not yet verified/);
    assert(!html.includes(email));
    assert.doesNotMatch(html, /Sarah Murphy|Email confirmed|Private account details|Private profile/);
}

(async () => {
    const hash = process.env.TEST_CERT_HASH;
    const browser = await chromium.launch({
        args: hash ? ['--ignore-certificate-errors-spki-list=' + hash] : []
    });
    try {
        const owner = await browser.newPage();
        const reader = await browser.newPage();
        const email = await register(owner, 'Sarah Murphy', 'GardenSarah');
        await login(owner, email, app);
        const home = await owner.innerText('main');
        for (const label of ['Welcome, GardenSarah','Email confirmed','Identity not yet verified'])
            assert(home.includes(label));
        await owner.getByText('My profile').click();
        const profile = owner.url();
        const details = await owner.innerText('main');
        assert(details.includes(email) && details.includes('Sarah Murphy') && details.includes('Email confirmed'));
        const pat = await register(reader, 'Pat Smith', 'PatSmith');
        await login(reader, pat, profile);
        await checkReader(reader, email);
        const toggle = owner.getByLabel('Private profile');
        assert(await toggle.isChecked());
        await toggle.uncheck();
        await owner.getByText('Save privacy').click();
        await owner.getByText('Privacy preference saved.').waitFor();
        await owner.reload();
        assert(!await toggle.isChecked());
        await checkReader(reader, email);

        await reader.goto(app);
        await reader.getByText('My profile').click();
        const token = await reader.locator('main form:has(#IsPrivate) input[name=__RequestVerificationToken]').inputValue();
        const invalid = await reader.request.post(profile, {form:{IsPrivate:'true'}});
        assert.equal(invalid.status(), 400);
        const denied = await reader.request.post(profile, {
            form:{IsPrivate:'true', __RequestVerificationToken:token}
        });
        assert.equal(denied.status(), 403);
        await reader.reload();
        assert(await reader.getByLabel('Private profile').isChecked());
        await owner.getByText('Sign out').click();
        await owner.waitForSelector('#Email');
        await login(owner, email, app);
        await owner.getByText('My profile').click();
        assert.equal(owner.url(), profile);
        assert(!await toggle.isChecked());
        await toggle.check();
        await owner.getByText('Save privacy').click();
        await owner.getByText('Privacy preference saved.').waitFor();
        await owner.reload();
        assert(await toggle.isChecked());
        console.log('Member profile journey passed');
        await require('./discover.e2e.cjs')(browser, owner, reader, app, profile);
        await require('./verify.e2e.cjs')(browser, owner, reader, app, profile, email, password);
        await require('./moderate.e2e.cjs')(browser, owner, reader, app, profile);
    } catch (error) {
        for (const context of browser.contexts())
            for (const page of context.pages())
                console.error(new URL(page.url()).pathname, (await page.innerText('body')).slice(0,350));
        throw error;
    } finally {
        await browser.close();
    }
})();
