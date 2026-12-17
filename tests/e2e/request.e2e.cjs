// US-0061 · Run against disposable development hosts with registration enabled.
// node request.e2e.cjs <member URL> <Mailpit URL> <sql container id> <sql password>
// Every step goes through the real UI except one documented seed (nearExpiry) that moves a request's expiry
// time to 20 hours away, because a request window can't be shortened through the UI.
const { execFileSync } = require('node:child_process');
const { chromium } = require('playwright-core');
const assert = require('node:assert/strict');

const [app, mail, sqlContainer, sqlPassword] = process.argv.slice(2);
const password = 'Example!61Test';
const run = Date.now();
const title = 'Extension ladder';
const quoted = '“' + title + '”';
const pickup = 'Celbridge, Kildare';
const purpose = 'Clearing the gutters on our bungalow before the storm';

const button = (page, name) => page.getByRole('button', {name, exact:true}).click();
const link = (page, name) => page.getByRole('link', {name, exact:true}).click();
const main = page => page.innerText('main');

async function confirmEmail(page, email) {
    for (let i = 0; i < 40; i++) {
        const inbox = await (await fetch(mail + '/api/v1/messages')).json();
        const item = inbox.messages.find(m => m.To[0].Address === email);
        if (item) {
            const message = await (await fetch(mail + '/api/v1/message/' + item.ID)).json();
            await page.goto(message.Text.match(/https:\/\/localhost:\d+\/Account\/ConfirmEmail\?code=\S+/)[0]);
            await page.getByText('Your email address has been confirmed.').waitFor();
            return;
        }
        await page.waitForTimeout(500);
    }
    throw Error('Confirmation mail missing');
}

async function fillRegistration(page, name, alias, email) {
    for (const [field, value] of Object.entries({
        FullName: name, ProfileName: alias, Email: email, Password: password, ConfirmPassword: password
    })) await page.fill('#Input_' + field, value);
    await page.check('#Input_PrivacyConsent');
    await page.check('#Input_IsAdult');
    await button(page, 'Register');
    await page.getByText('Check your email for next steps.').waitFor();
}

async function signIn(page, email) {
    await page.fill('#Email', email);
    await page.fill('#Password', password);
    await button(page, 'Sign in');
}

async function activity(page) {
    await page.goto(app + '/Activity');
    return main(page);
}

// Test-only seed. The id comes from the request page URL and is checked as a GUID before it reaches SQL.
function nearExpiry(requestId) {
    if (!/^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/.test(requestId)) throw Error('Unexpected request id');
    const sql = 'UPDATE [MarketConnectDb].[dbo].[ListingRequests] SET [ExpiresAt] = DATEADD(hour, 20, SYSDATETIMEOFFSET()) ' +
        `WHERE [Id] = '${requestId}' AND [State] = 0; IF @@ROWCOUNT <> 1 THROW 50001, 'Open request not found', 1;`;
    execFileSync('docker', ['exec', sqlContainer, '/opt/mssql-tools18/bin/sqlcmd',
        '-S', 'localhost', '-U', 'sa', '-P', sqlPassword, '-C', '-I', '-b', '-Q', sql], { encoding:'utf8' });
}

async function fillRequest(page, windowDays) {
    await page.fill('#Purpose', purpose);
    await page.fill('#From', await page.getAttribute('#From', 'min'));
    await page.check(`input[name=WindowDays][value="${windowDays}"]`);
}

async function listingRow(page) {
    await page.goto(app + '/Listings/Mine');
    return page.locator('article').filter({hasText:title});
}

(async () => {
    const hash = process.env.TEST_CERT_HASH;
    const browser = await chromium.launch({
        args: hash ? ['--ignore-certificate-errors-spki-list=' + hash] : []
    });
    try {
        const sharer = await browser.newPage();
        const seeker = await browser.newPage();
        for (const page of [sharer, seeker]) page.setDefaultTimeout(10000);

        // The Sharer joins the ordinary way and publishes a listing.
        const sharerEmail = 'darashares' + run + '@example.test';
        await sharer.goto(app);
        await link(sharer, 'Create an account');
        await fillRegistration(sharer, 'Dara Walsh', 'DaraShares', sharerEmail);
        await confirmEmail(sharer, sharerEmail);
        await sharer.goto(app);
        await signIn(sharer, sharerEmail);
        await sharer.waitForURL(app + '/');
        await link(sharer, 'My listings');
        await link(sharer, 'List an item');
        await sharer.fill('#Input_Pickup', pickup);
        await sharer.fill('#Input_Title', title);
        await sharer.fill('#Input_Description', 'Aluminium, reaches a two-storey gutter');
        const photo = await sharer.screenshot({clip:{x:0,y:0,width:50,height:50}});
        await sharer.setInputFiles('[name=uploads]', {name:'ladder.png', mimeType:'image/png', buffer:photo});
        await button(sharer, 'Preview listing');
        await button(sharer, 'Publish listing');
        await sharer.getByText('Listing published.').waitFor();

        // Demo 1, AC-1 and AC-2: a Visitor searches, is asked to join, and "Not now" keeps their search.
        await seeker.goto(app + '/Discover');
        await seeker.fill('#AreaName', pickup);
        await seeker.fill('#Keyword', 'ladder');
        await seeker.selectOption('#Kind', 'Item');
        await button(seeker, 'Search');
        const search = seeker.url();
        await link(seeker, title);
        await link(seeker, 'Request this listing');
        await seeker.waitForURL(/\/Join\?/);
        const prompt = await main(seeker);
        assert(prompt.includes('Request ' + quoted));
        assert(prompt.includes('An account lets you request listings, receive Activity alerts and see Member distance and verification details.'));
        await seeker.screenshot({path:'../../artifacts/request/join.png', fullPage:true});
        await link(seeker, 'Not now');
        assert.equal(seeker.url(), search);
        assert.equal(await seeker.inputValue('#Keyword'), 'ladder');
        assert.equal(await seeker.inputValue('#Kind'), 'Item');

        // The Visitor registers, confirms, signs in and lands on the request form.
        await link(seeker, title);
        const listingId = new URL(seeker.url()).pathname.split('/').pop();
        await link(seeker, 'Request this listing');
        await link(seeker, 'Create an account');
        assert.equal(await seeker.getByRole('link', {name:'Back to browsing'}).getAttribute('href'), app + '/Join?handler=Cancel');
        const seekerEmail = 'niamhasks' + run + '@example.test';
        await fillRegistration(seeker, 'Niamh Byrne', 'NiamhAsks', seekerEmail);
        await confirmEmail(seeker, seekerEmail);
        await link(seeker, 'Sign in');
        await signIn(seeker, seekerEmail);
        await seeker.waitForURL(app + '/Listings/Request/' + listingId);
        console.log('Returned to the request form after registration');

        // AC-3, AC-4, AC-11: submit, then both parties see it in Activity and Requests.
        await fillRequest(seeker, 7);
        await button(seeker, 'Send request');
        await seeker.waitForURL(/\/Requests\/Details\//);
        const firstRequest = new URL(seeker.url()).pathname.split('/').pop();
        assert((await activity(seeker)).includes('Request sent for ' + quoted));
        assert((await activity(sharer)).includes('New request for ' + quoted + ' from NiamhAsks'));
        await seeker.goto(app + '/Requests');
        await seeker.getByRole('link', {name:title + ' · to DaraShares'}).waitFor();
        await sharer.goto(app + '/Requests');
        await link(sharer, title + ' · from NiamhAsks');

        // AC-6: the Sharer sees the Seeker's trust summary and nothing private.
        await sharer.getByRole('heading', {name:'Requested by'}).waitFor();
        const review = await main(sharer);
        assert(review.includes('NiamhAsks') && review.includes(purpose));
        assert.doesNotMatch(review, /Niamh Byrne|@example\.test/);
        await sharer.screenshot({path:'../../artifacts/request/review.png', fullPage:true});

        // AC-10: a material edit alerts the Seeker with the changed fields.
        await link(await listingRow(sharer), 'Edit');
        await sharer.fill('#Input_Pickup', 'Maynooth, Kildare');
        await button(sharer, 'Save changes');
        await button(sharer, 'Confirm changes');
        await sharer.waitForURL(app + '/Listings/Mine');
        assert((await activity(seeker)).includes(quoted + ' was updated: pickup area'));
        console.log('US-0061 demo 1 passed');

        // Demo 2, AC-7: the Sharer declines and the Seeker is told.
        await sharer.goto(app + '/Requests/Details/' + firstRequest);
        await link(sharer, 'Decline this request');
        await button(sharer, 'Decline request');
        await sharer.getByText('Request declined.').waitFor();
        assert((await activity(seeker)).includes('Your request for ' + quoted + ' was declined'));

        // AC-12: a listing paused while the Seeker fills the form isn't requestable, and pausing alerts no one.
        await seeker.goto(app + '/Listings/Request/' + listingId);
        await fillRequest(seeker, 14);
        await button(await listingRow(sharer), 'Mark unavailable');
        await sharer.getByText(/Item · Unavailable/).waitFor();
        await button(seeker, 'Send request');
        await seeker.getByText('This listing is no longer available.').waitFor();
        await button(await listingRow(sharer), 'Make available');
        await sharer.getByText(/Item · Available/).waitFor();
        assert.equal(((await activity(seeker)).match(/was updated/g) ?? []).length, 1);

        // AC-5, AC-8, AC-9: a 14-day request near its expiry is pinned, nudged once and kept open.
        await seeker.goto(app + '/Listings/Request/' + listingId);
        await fillRequest(seeker, 14);
        await button(seeker, 'Send request');
        await seeker.waitForURL(/\/Requests\/Details\//);
        const secondRequest = new URL(seeker.url()).pathname.split('/').pop();
        nearExpiry(secondRequest);
        const attention = seeker.locator('section[aria-labelledby=attention-heading]');
        await seeker.goto(app + '/Activity');
        assert.match(await attention.locator('strong').innerText(), /^Expires in (19|20) hours$/);
        const nudge = 'Your request for ' + quoted + ' expires within 24 hours. Keep it open?';
        for (let i = 0; !(await main(seeker)).includes(nudge); i++) {
            if (i === 45) throw Error('The request clock did not nudge within 90 seconds');
            await seeker.waitForTimeout(2000);
            await seeker.reload();
        }
        await seeker.screenshot({path:'../../artifacts/request/nudge.png', fullPage:true});
        await attention.getByRole('button', {name:'Keep open'}).click();
        await seeker.waitForURL(app + '/Requests/Details/' + secondRequest);
        await seeker.getByText(/^Kept open until /).waitFor();
        await seeker.goto(app + '/Activity');
        assert.equal(await attention.count(), 0);
        assert.equal(((await main(seeker)).match(/expires within 24 hours/g) ?? []).length, 1);
        console.log('US-0061 demo 2 passed');
    } catch (error) {
        for (const context of browser.contexts())
            for (const page of context.pages())
                console.error(new URL(page.url()).pathname, (await page.innerText('body')).slice(0,500));
        throw error;
    } finally {
        await browser.close();
    }
})().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
