const assert = require('node:assert/strict');

module.exports = async function moderate(browser, owner, reporter, app, profile) {
    const authority = process.env.Registration__Authority;
    const queue = authority + '/Moderation';
    const suspensions = authority + '/Admin/Suspensions';
    const memberId = new URL(profile).pathname.split('/').pop();
    const admin = await browser.newPage();
    const moderator = await browser.newPage();
    const visitor = await browser.newPage();
    const button = (page, name) => page.getByRole('button', {name, exact:true}).click();
    const link = (page, name) => page.getByRole('link', {name, exact:true}).click();
    const row = (page, title) => page.locator('article').filter({has:page.getByRole('heading', {name:title, exact:true})});

    async function signIn(page, username, path) {
        await page.goto(authority + '/Account/Login?returnUrl=' + encodeURIComponent(path));
        await page.fill('#Input_Username', username + '@sales.local');
        await page.fill('#Input_Password', process.env.Seed__TestUserPassword);
        await page.click('button[type=submit]');
        await page.waitForURL(authority + path);
    }

    async function createListing(title) {
        await owner.goto(app + '/Listings/Mine');
        await link(owner, 'List an item');
        await owner.fill('#Input_Title', title);
        await owner.fill('#Input_Description', 'Available locally');
        await owner.fill('#Input_Pickup', 'Maynooth, Kildare');
        const photo = await owner.screenshot({clip:{x:0, y:0, width:50, height:50}});
        await owner.setInputFiles('[name=uploads]', {name:'sample.png', mimeType:'image/png', buffer:photo});
        await button(owner, 'Preview listing');
        await button(owner, 'Publish listing');
        const href = await row(owner, title).getByRole('link', {name:'Edit', exact:true}).getAttribute('href');
        return href.split('/').pop();
    }

    async function report(kind, id, note) {
        await reporter.goto(app + '/report/' + kind + '/' + id);
        await reporter.check('input[value=Other]');
        await reporter.fill('#Detail', note);
        await button(reporter, 'Submit report');
        await reporter.getByRole('heading', {name:'Report received'}).waitFor();
    }

    async function claim(title) {
        await moderator.goto(queue);
        await row(moderator, title).getByRole('button', {name:/Claim and review case|Resume case/}).click();
        await moderator.getByRole('heading', {name:title.replace(' · ', ' case · '), exact:true}).waitFor();
    }

    async function resolve(buttonName, field, reason) {
        await moderator.getByRole('button', {name:buttonName, exact:true})
            .locator('xpath=ancestor::form').locator('[name=' + field + ']').fill(reason);
        await button(moderator, buttonName);
        await moderator.waitForURL(queue);
    }

    async function alert(page, name) {
        await page.goto(app + '/Activity');
        const target = page.getByRole('link', {name, exact:true}).first();
        const href = await target.getAttribute('href');
        await target.click();
        return new URL(href, app).href;
    }

    try {
        await signIn(admin, 'admin', '/Admin/Moderators');
        await admin.fill('[name=staff]', 'testuser@sales.local');
        await button(admin, 'Grant moderator access');
        await admin.getByText('Moderator access granted.').waitFor();
        await signIn(moderator, 'testuser', '/Moderation');

        // Group repeat reports and reorder a newer case before the unassigned one.
        const removed = await createListing('Unsafe ladder');
        const revised = await createListing('Garden spade');
        await report('listing', removed, 'Loose steps');
        await report('listing', removed, 'Missing safety catch');
        await report('listing', revised, 'Duplicate complaint');
        await moderator.goto(queue);
        await row(moderator, 'Listing · Unsafe ladder').getByText(/Reports: 2/).waitFor();
        await claim('Listing · Garden spade');
        await moderator.selectOption('[name=severity]', {label:'Critical'});
        await button(moderator, 'Update severity');
        await moderator.getByText('Severity updated to Critical.').waitFor();
        await moderator.goto(queue);
        assert.equal(await moderator.locator('article h2').first().textContent(), 'Listing · Garden spade');
        await claim('Listing · Garden spade');
        await resolve('Dismiss report', 'reason', 'No policy breach');
        await alert(reporter, 'Your report was reviewed and dismissed.');
        await reporter.getByRole('heading', {name:'Report outcome'}).waitFor();
        assert.doesNotMatch(await reporter.locator('main').innerText(), /No policy breach|Duplicate complaint/);

        await claim('Listing · Unsafe ladder');
        await resolve('Remove listing', 'reason', 'Unsafe steps');
        await alert(owner, 'Listing removed: Unsafe steps');
        await owner.getByText('Moderator reason: Unsafe steps').waitFor();
        assert.match(owner.url(), /\/Listings\/Removed\//);
        assert.equal((await visitor.request.get(app + '/Listings/Details/' + removed)).status(), 404);

        // Soft removal, resubmission, approval and a second removal after approval.
        await report('listing', revised, 'Clarify the condition');
        await claim('Listing · Garden spade');
        await moderator.check('[name=removalMode][value=soft]');
        await resolve('Remove listing', 'reason', 'Describe the handle');
        await owner.goto(app + '/Activity');
        await owner.getByRole('link', {name:/Describe the handle/}).click();
        await owner.waitForURL('**/Listings/Edit/' + revised);
        await owner.fill('#Input_Description', 'Handle replaced this year');
        await button(owner, 'Save changes');
        await button(owner, 'Confirm changes');
        await claim('Listing · Garden spade');
        await button(moderator, 'Approve and restore listing');
        const oldApproval = await alert(owner, 'Your revised listing was approved and restored.');
        await owner.waitForURL('**/Listings/Details/' + revised);
        await report('listing', revised, 'New concern');
        await claim('Listing · Garden spade');
        await resolve('Remove listing', 'reason', 'Prohibited item');
        await owner.goto(oldApproval);
        await owner.getByText('Moderator reason: Prohibited item').waitFor();

        // Resolve a warning, then escalate and exercise suspension and reinstatement.
        await report('profile', memberId, 'First incident');
        await claim('Profile · GardenSarah');
        await resolve('Record formal warning', 'reason', 'Keep interactions respectful');
        const warning = await alert(owner, 'Formal warning: Keep interactions respectful');
        await owner.getByRole('heading', {name:'Formal warning'}).waitFor();
        assert.equal((await reporter.request.get(warning)).status(), 404);
        const active = await createListing('Garden fork');
        await report('profile', memberId, 'Repeated incident');
        await claim('Profile · GardenSarah');
        await resolve('Escalate for suspension', 'escalationNote', 'Review repeated incident');
        await admin.goto(suspensions);
        await row(admin, 'GardenSarah').getByRole('link', {name:'GardenSarah'}).click();
        // Submit whitespace so the server validates the required reason.
        await admin.fill('#Reason', '   ');
        await button(admin, 'Suspend Member');
        await admin.getByText('Enter a reason of 1 to 500 characters.').waitFor();
        await admin.fill('#Reason', 'Repeated harassment');
        await button(admin, 'Suspend Member');
        await admin.getByText('Member suspended.').waitFor();
        await owner.goto(app + '/Discover');
        await owner.getByRole('heading', {name:'Account suspended'}).waitFor();
        await owner.getByText('Repeated harassment').waitFor();
        assert.equal((await visitor.request.get(app + '/Listings/Details/' + active)).status(), 404);
        await alert(reporter, 'Your report was upheld and action was taken.');
        await reporter.getByRole('heading', {name:'Report outcome'}).waitFor();
        assert.doesNotMatch(await reporter.locator('main').innerText(), /harassment|suspend|Review repeated incident/);

        await admin.fill('[name=search]', memberId);
        await button(admin, 'Search');
        await link(admin, 'GardenSarah');
        await admin.fill('#Reason', 'Review complete');
        await button(admin, 'Reinstate Member');
        await admin.getByText('Member reinstated.').waitFor();
        await alert(owner, 'Your account has been reinstated.');
        await owner.waitForURL('**/Listings/Mine');
        assert.equal((await visitor.request.get(app + '/Listings/Details/' + active)).status(), 200);
        assert.equal((await visitor.request.get(app + '/Listings/Details/' + removed)).status(), 404);
        await link(admin, 'Suspension history');
        const year = String(new Date().getUTCFullYear() + 7);
        await admin.getByText('Review complete', {exact:true}).waitFor();
        await admin.getByText(new RegExp('Retain until ' + year)).waitFor();
        await moderator.goto(queue + '/History');
        await moderator.getByRole('heading', {name:/GardenSarah \(UpheldSuspended\)/}).waitFor();
        await moderator.getByText(new RegExp('Retained until: ' + year)).first().waitFor();
        console.log('US-0060 Moderation journeys passed');
    } catch (error) {
        for (const page of [owner, reporter, admin, moderator]) {
            const main = await page.locator('main').textContent({timeout:2000}).catch(() => '');
            console.error(new URL(page.url()).pathname, main.trim().replace(/\s+/g, ' ').slice(0, 400));
        }
        throw error;
    } finally {
        await Promise.all([admin.close(), moderator.close(), visitor.close()]);
    }
};
