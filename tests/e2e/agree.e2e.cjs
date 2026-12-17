// US-0062 · Run against disposable development hosts with registration enabled, after the earlier journeys.
// node agree.e2e.cjs <member URL> <Mailpit URL>
// Every step goes through the real UI on the member and staff hosts. Staff sign in with the seeded accounts.
// AC-8's deletion step waits for M2 (US-0057 T-5), which ships the account deletion page.
const { chromium } = require('playwright-core');
const assert = require('node:assert/strict');

const [app, mail] = process.argv.slice(2);
const authority = process.env.Registration__Authority;
const password = 'Example!62Test';
const run = Date.now();
const pickup = 'Maynooth, Kildare';
const quoted = title => '“' + title + '”';

const button = (page, name) => page.getByRole('button', {name, exact:true}).click();
const link = (page, name) => page.getByRole('link', {name, exact:true}).click();
const main = page => page.innerText('main');
const addDays = (iso, days) => {
    const date = new Date(iso + 'T00:00:00Z');
    date.setUTCDate(date.getUTCDate() + days);
    return date.toISOString().slice(0, 10);
};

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

// A Member joins the ordinary way: register, confirm by email, sign in.
async function join(page, name, alias) {
    const email = alias.toLowerCase() + run + '@example.test';
    await page.goto(app);
    await link(page, 'Create an account');
    for (const [field, value] of Object.entries({
        FullName: name, ProfileName: alias, Email: email, Password: password, ConfirmPassword: password
    })) await page.fill('#Input_' + field, value);
    await page.check('#Input_PrivacyConsent');
    await page.check('#Input_IsAdult');
    await button(page, 'Register');
    await page.getByText('Check your email for next steps.').waitFor();
    await confirmEmail(page, email);
    await page.goto(app);
    await page.fill('#Email', email);
    await page.fill('#Password', password);
    await button(page, 'Sign in');
    await page.waitForURL(app + '/');
}

async function staffSignIn(page, username, path) {
    await page.goto(authority + '/Account/Login?returnUrl=' + encodeURIComponent(path));
    await page.fill('#Input_Username', username + '@sales.local');
    await page.fill('#Input_Password', process.env.Seed__TestUserPassword);
    await page.click('button[type=submit]');
    await page.waitForURL(authority + path);
}

async function list(owner, title) {
    await owner.goto(app + '/Listings/Mine');
    await link(owner, 'List an item');
    await owner.fill('#Input_Pickup', pickup);
    await owner.fill('#Input_Title', title);
    await owner.fill('#Input_Description', 'Available to neighbours');
    const photo = await owner.screenshot({clip:{x:0, y:0, width:50, height:50}});
    await owner.setInputFiles('[name=uploads]', {name:'item.png', mimeType:'image/png', buffer:photo});
    await button(owner, 'Preview listing');
    await button(owner, 'Publish listing');
    await owner.getByText('Listing published.').waitFor();
    const row = owner.locator('article').filter({hasText:title});
    return (await row.getByRole('link', {name:'Edit', exact:true}).getAttribute('href')).split('/').pop();
}

async function request(seeker, listingId) {
    await seeker.goto(app + '/Listings/Request/' + listingId);
    await seeker.fill('#Purpose', 'Weekend job at home, I will look after it');
    const from = await seeker.getAttribute('#From', 'min');
    await seeker.fill('#From', from);
    await seeker.fill('#Until', addDays(from, 1));
    await seeker.check('input[name=WindowDays][value="7"]');
    await button(seeker, 'Send request');
    await seeker.waitForURL(/\/Requests\/Details\//);
    return new URL(seeker.url()).pathname.split('/').pop();
}

// The Sharer accepts through the confirm step and lands on the new exchange.
async function accept(sharer, requestId) {
    await sharer.goto(app + '/Requests/Details/' + requestId);
    await link(sharer, 'Accept this request');
    await button(sharer, 'Accept request');
    await sharer.waitForURL(/\/Exchanges\/Details\//);
    return sharer.url().split('#')[0];
}

async function activity(page) {
    await page.goto(app + '/Activity');
    return main(page);
}

async function followAlert(page, name) {
    await page.goto(app + '/Activity');
    await page.getByRole('link', {name, exact:true}).first().click();
}

async function inDiscovery(page, title) {
    await page.goto(app + '/Discover');
    await page.fill('#AreaName', pickup);
    await page.fill('#Keyword', title);
    await button(page, 'Search');
    return (await page.getByRole('link', {name:title, exact:true}).count()) > 0;
}

async function send(page, text) {
    await page.fill('#Body', text);
    await button(page, 'Send');
    await page.getByText(text).waitFor();
}

const agreedTerms = page => page.locator('#terms > dl').innerText();

(async () => {
    const hash = process.env.TEST_CERT_HASH;
    const browser = await chromium.launch({
        args: hash ? ['--ignore-certificate-errors-spki-list=' + hash] : []
    });
    try {
        const [sharer, seeker, other, moderator, admin] = await Promise.all(
            Array.from({length:5}, () => browser.newPage()));
        for (const page of [sharer, seeker, other, moderator, admin]) page.setDefaultTimeout(10000);
        await join(sharer, 'Dara Walsh', 'DaraAgrees');
        await join(seeker, 'Niamh Byrne', 'NiamhAgrees');
        await join(other, 'Ciara Doyle', 'CiaraAgrees');

        // Demo 1, AC-1 and AC-10: Dara accepts Niamh's request, which holds the ladder.
        const ladder = 'Step ladder';
        const ladderId = await list(sharer, ladder);
        const niamhRequest = await request(seeker, ladderId);
        const ciaraRequest = await request(other, ladderId);
        const exchange = await accept(sharer, niamhRequest);
        await sharer.getByText('Agreeing terms').waitFor();

        // AC-2: Niamh follows the alert to the exchange, and they talk privately.
        await followAlert(seeker, 'DaraAgrees accepted your request for ' + quoted(ladder));
        await seeker.waitForURL(exchange);
        await send(seeker, 'Can I collect it on Saturday morning?');
        assert((await activity(sharer)).includes('New messages from NiamhAgrees'));
        await sharer.goto(exchange);
        await send(sharer, 'Saturday works. Ring me on 087 123 4567 when you are outside.');

        // AC-3: Niamh proposes terms prefilled from her request, and Dara accepts them.
        await seeker.goto(exchange);
        await link(seeker, 'Propose terms');
        const handover = await seeker.inputValue('#HandoverOn');
        assert.equal(await seeker.inputValue('#ReturnBy'), addDays(handover, 1));
        await seeker.fill('#InReturn', 'A dozen eggs');
        await button(seeker, 'Propose terms');
        await seeker.getByText('Terms proposed.').waitFor();
        await sharer.goto(exchange);
        await button(sharer, 'Accept terms');
        await sharer.getByText('Terms agreed.').waitFor();
        const original = await agreedTerms(sharer);
        assert.match(original, /A dozen eggs/);
        await seeker.goto(exchange);
        assert.equal(await agreedTerms(seeker), original);

        // AC-4: Dara proposes a later return. Both still see the agreed terms until Niamh accepts.
        await sharer.goto(exchange);
        await link(sharer, 'Propose a change');
        await sharer.fill('#ReturnBy', addDays(handover, 3));
        await button(sharer, 'Propose change');
        await sharer.getByRole('heading', {name:'Proposed change'}).waitFor();
        for (const page of [sharer, seeker]) {
            await page.goto(exchange);
            assert.equal(await agreedTerms(page), original);
            await page.getByText(/^Return by: .+ → .+$/).waitFor();
        }
        await seeker.screenshot({path:'../../artifacts/agree/proposed-change.png', fullPage:true});
        await button(seeker, 'Accept change');
        await seeker.getByText('Terms agreed.').waitFor();
        assert.notEqual(await agreedTerms(seeker), original);
        assert((await activity(sharer)).includes('NiamhAgrees accepted your change to the terms for ' + quoted(ladder)));

        // AC-10: Ciara's request waits on hold, and the ladder leaves discovery but its page says it's held.
        await other.goto(app + '/Requests/Details/' + ciaraRequest);
        await other.getByText('On hold: the Sharer is arranging this listing with someone else.').waitFor();
        assert.equal(await inDiscovery(other, ladder), false);
        await other.goto(app + '/Listings/Details/' + ladderId);
        await other.getByText('Held for an exchange.').waitFor();
        console.log('US-0062 demo 1 passed');
        const handoverOn = process.env.Features__Handover === 'true';
        const lending = require('./lend.e2e.cjs');
        const helpers = {app, pickup, quoted, button, link, main, addDays, list, request, accept, activity, inDiscovery, send};
        let loan = null;
        if (handoverOn) {
            await require('./collect.e2e.cjs')(sharer, seeker, {app, pickup, button, link, accept, addDays});
            loan = await lending.lend(sharer, seeker, helpers);
        }

        // Demo 2, AC-5: Niamh abandons a negotiation. Dara is told and the trimmer is requestable again.
        const trimmer = 'Hedge trimmer';
        const trimmerId = await list(sharer, trimmer);
        const trimmerExchange = await accept(sharer, await request(seeker, trimmerId));
        assert.equal(await inDiscovery(seeker, trimmer), false);
        await seeker.goto(trimmerExchange);
        await link(seeker, 'Abandon negotiation');
        await seeker.getByRole('heading', {name:'Abandon this negotiation?'}).waitFor();
        await button(seeker, 'Abandon negotiation');
        await seeker.getByText('Exchange ended.').waitFor();
        assert((await activity(sharer)).includes('NiamhAgrees ended the negotiation for ' + quoted(trimmer)));
        assert.equal(await inDiscovery(other, trimmer), true);

        // AC-6 and AC-7: Dara cancels the agreed ladder exchange with a reason. No review is offered.
        await sharer.goto(exchange);
        await link(sharer, 'Cancel exchange');
        await sharer.check('input[name=EndReason][value=PlansChanged]');
        await sharer.fill('#EndDetail', 'I need it for my own roof this weekend.');
        await button(sharer, 'Cancel exchange');
        await sharer.getByText('Exchange ended.').waitFor();
        await followAlert(seeker, 'DaraAgrees cancelled the exchange for ' + quoted(ladder) + ': Plans changed');
        await seeker.waitForURL(exchange);
        const ended = await main(seeker);
        assert(ended.includes('This exchange has ended') && ended.includes('I need it for my own roof this weekend.'));
        assert(ended.includes('No review can be left for an exchange that didn\'t happen.'));
        assert.doesNotMatch(ended, /Leave a review|Write a review/);
        assert.equal(await seeker.locator('main form').count(), 0);
        assert.equal(await inDiscovery(other, ladder), true);
        await seeker.screenshot({path:'../../artifacts/agree/cancelled.png', fullPage:true});

        // AC-9: Ciara reports her conversation with Dara about the washer.
        const washer = 'Pressure washer';
        const washerExchange = await accept(sharer, await request(other, await list(sharer, washer)));
        const abuse = 'Answer me now or you will regret it.';
        await send(sharer, abuse);
        await other.goto(washerExchange);
        await link(other, 'Report this conversation');
        await other.getByText('Your conversation with DaraAgrees about ' + quoted(washer)).waitFor();
        await other.check('input[value=HarassmentOrAbuse]');
        await button(other, 'Submit report');
        await other.getByRole('heading', {name:'Report received'}).waitFor();

        // A Moderator claims the case, sees no content until opening it, and every view is listed.
        await staffSignIn(admin, 'admin', '/Admin/Moderators');
        await admin.fill('[name=staff]', 'testuser@sales.local');
        await button(admin, 'Grant moderator access');
        await admin.getByText(/Moderator access granted\.|No change made/).waitFor();
        await staffSignIn(moderator, 'testuser', '/Moderation');
        const subject = 'Conversation about ' + quoted(washer);
        await moderator.locator('article').filter({has:moderator.getByRole('heading', {name:'Conversation · ' + subject, exact:true})})
            .getByRole('button', {name:/Claim and review case|Resume case/}).click();
        await moderator.getByRole('heading', {name:'Conversation case · ' + subject, exact:true}).waitFor();
        assert.doesNotMatch(await main(moderator), /regret it/);
        await moderator.getByText('No Moderator has opened this conversation.').waitFor();
        await button(moderator, 'Open conversation for investigation');
        await moderator.getByText(abuse).waitFor();
        await moderator.getByText(/opened the conversation/).waitFor();
        await moderator.reload();
        await moderator.getByText(/viewed the conversation/).first().waitFor();
        await moderator.screenshot({path:'../../artifacts/agree/moderator-opened.png', fullPage:true});
        assert.doesNotMatch(await activity(sharer), /opened|Moderator/);

        // The Moderator escalates, and the Administrator suspends Dara from the escalation.
        await moderator.getByRole('button', {name:'Escalate for suspension', exact:true})
            .locator('xpath=ancestor::form').locator('[name=escalationNote]').fill('Threatening messages in an exchange');
        await button(moderator, 'Escalate for suspension');
        await moderator.waitForURL(authority + '/Moderation');
        await admin.goto(authority + '/Admin/Suspensions');
        await admin.locator('article').filter({has:admin.getByRole('heading', {name:'DaraAgrees', exact:true})})
            .getByRole('link', {name:'DaraAgrees', exact:true}).click();
        await admin.getByText('Threatening messages in an exchange').waitFor();
        await admin.fill('#Reason', 'Threatening another Member');
        await button(admin, 'Suspend Member');
        await admin.getByText('Member suspended.').waitFor();

        // AC-12: Ciara is told the exchange is no longer active, with no reason given.
        const closure = 'Your exchange for ' + quoted(washer) + ' is no longer active';
        for (let i = 0; !(await activity(other)).includes(closure); i++) {
            if (i === 45) throw Error('The exchange was not closed within 90 seconds');
            await other.waitForTimeout(2000);
        }
        await followAlert(other, closure);
        await other.waitForURL(washerExchange);
        const closed = await main(other);
        assert(closed.includes('No longer active') && closed.includes('The exchange is no longer active'));
        assert.doesNotMatch(closed, /suspen|Threatening/i);
        assert((await activity(other)).includes('Your report was upheld and action was taken.'));
        console.log('US-0062 demo 2 passed');
        if (loan) await lending.windDown(sharer, seeker, helpers, loan);
        console.log('US-0062 AC-8 deletion step deferred to M2 US-0057 T-5');
    } catch (error) {
        for (const context of browser.contexts())
            for (const page of context.pages())
                console.error(new URL(page.url()).pathname, (await page.innerText('body').catch(() => '')).slice(0, 500));
        throw error;
    } finally {
        await browser.close();
    }
})().catch(error => {
    console.error(error);
    process.exitCode = 1;
});
