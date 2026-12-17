const assert = require('node:assert/strict');

// US-0064 · Called from agree.e2e.cjs with its signed-in sessions when Features:Handover is on.
// lend runs straight after the M8 collection journey. windDown runs after the staff host suspends the Sharer.

const months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
// The pages show dates as "d MMM yyyy".
const display = iso => {
    const date = new Date(iso + 'T00:00:00Z');
    return date.getUTCDate() + ' ' + months[date.getUTCMonth()] + ' ' + date.getUTCFullYear();
};

// A redirect keeps the fragment of the page it left, such as #loan.
const suspended = url => url.pathname === '/Suspended';

const narrow = page => page.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth);

async function waitForAlert(page, h, text) {
    for (let i = 0; !(await h.activity(page)).includes(text); i++) {
        if (i === 45) throw Error('Alert missing after 90 seconds: ' + text);
        await page.waitForTimeout(2000);
    }
}

// Lists an item, agrees terms from the request, and has the Sharer confirm the handover.
async function agree(sharer, seeker, h, title) {
    const listingId = await h.list(sharer, title);
    const exchange = await h.accept(sharer, await h.request(seeker, listingId));
    await seeker.goto(exchange);
    await h.link(seeker, 'Propose terms');
    const due = await seeker.inputValue('#ReturnBy');
    await h.button(seeker, 'Propose terms');
    await seeker.getByText('Terms proposed.').waitFor();
    await sharer.goto(exchange);
    await h.button(sharer, 'Accept terms');
    await sharer.getByText('Terms agreed.').waitFor();
    await h.link(sharer, "I've handed over the item");
    await sharer.getByText('Confirm the handover on the agreed terms, with return by ' + display(due)).waitFor();
    await h.button(sharer, 'Confirm');
    await sharer.getByText(/Waiting for NiamhAgrees to confirm handover/).waitFor();
    return {listingId, exchange, due};
}

async function lend(sharer, seeker, h) {
    // AC-1 and AC-2: the second confirmation, made by keyboard on a narrow screen, starts the loan.
    const drill = 'Lending drill';
    const {listingId, exchange, due} = await agree(sharer, seeker, h, drill);
    const size = seeker.viewportSize();
    await seeker.setViewportSize({width:375, height:720});
    await seeker.goto(exchange);
    const received = seeker.getByRole('link', {name:"I've received the item"});
    await received.press('Enter');
    await seeker.getByText('This starts the loan, due back by ' + display(due)).waitFor();
    await seeker.getByRole('link', {name:'Go back'}).press('Enter');
    await seeker.locator('#handover-action:focus').waitFor();
    await received.press('Enter');
    await seeker.getByRole('button', {name:'Confirm', exact:true}).press('Enter');
    await seeker.getByRole('heading', {name:'On loan'}).waitFor();
    await seeker.getByText('due back by ' + display(due)).first().waitFor();
    assert(await narrow(seeker));
    await seeker.setViewportSize(size);
    for (const page of [sharer, seeker]) {
        await page.goto(exchange);
        assert.equal(await page.getByText('Cancel exchange').count(), 0);
        await page.getByText("This loan can't be cancelled.").waitFor();
    }
    assert((await h.activity(sharer)).includes('The loan of ' + h.quoted(drill) + ' has started. It is due back by ' + display(due)));

    // AC-3 to AC-6: the drill stays visible as on loan, can't be requested, and is listed under Borrowed and Lent out.
    await seeker.goto(h.app + '/Discover');
    await seeker.fill('#AreaName', h.pickup);
    await seeker.fill('#Keyword', drill);
    await h.button(seeker, 'Search');
    await seeker.getByRole('link', {name:drill, exact:true}).first().waitFor();
    await seeker.getByText('On loan · back by ' + display(due)).first().waitFor();
    await seeker.check('input[name=AvailableNow]');
    await h.button(seeker, 'Search');
    await seeker.waitForURL(/AvailableNow=true/i);
    assert.equal(await seeker.getByRole('link', {name:drill, exact:true}).count(), 0);
    await seeker.goto(h.app + '/Listings/Details/' + listingId);
    await seeker.getByText("On loan · back by " + display(due)).first().waitFor();
    assert.equal(await seeker.getByRole('link', {name:'Request this listing'}).count(), 0);
    await seeker.goto(h.app + '/Exchanges');
    await seeker.getByRole('region', {name:'Borrowed'}).getByRole('link', {name:drill}).waitFor();
    await sharer.goto(h.app + '/Exchanges');
    await sharer.getByRole('region', {name:'Lent out'}).getByRole('link', {name:drill}).waitFor();

    // AC-5 and AC-6: during the loan the Sharer can edit but not pause or delete, and is told when deletion opens.
    await sharer.goto(h.app + '/Listings/Mine');
    const row = sharer.locator('article').filter({hasText:drill});
    await row.getByText('On loan · back by ' + display(due)).waitFor();
    assert.equal(await row.getByRole('button', {name:/Mark unavailable|Make available/}).count(), 0);
    assert(await row.getByRole('button', {name:'Delete listing'}).isDisabled());
    await row.getByText('You can delete this after ' + h.quoted(drill) + ' is returned (due ' + display(due) + ').').waitFor();
    await row.getByRole('link', {name:'Edit', exact:true}).click();
    await sharer.getByText('Managed by the loan. Change the due date from the exchange.').waitFor();

    // AC-10 to AC-13: Dara extends, they talk, Niamh reports the return and Dara confirms it.
    const extended = h.addDays(due, 2);
    await sharer.goto(exchange);
    await sharer.fill('#NewDueOn', extended);
    await h.button(sharer, 'Extend loan');
    await sharer.getByText('Loan extended.').waitFor();
    await waitForAlert(seeker, h, 'DaraAgrees extended the loan of ' + h.quoted(drill) + '. It is now due back by ' + display(extended) + '.');
    await seeker.goto(exchange);
    await seeker.getByText('To change the due date, ask DaraAgrees in the conversation.').waitFor();
    await h.send(seeker, 'I can drop it back this evening.');
    await h.link(seeker, "I've given it back");
    await seeker.getByText(/Only DaraAgrees can close the\s+loan/).waitFor();
    await h.button(seeker, 'Confirm');
    await seeker.getByText('Return reported.').waitFor();
    await seeker.getByText('Waiting for DaraAgrees to confirm the return.').waitFor();
    await waitForAlert(sharer, h, 'NiamhAgrees says ' + h.quoted(drill) + ' has been given back.');
    await sharer.goto(exchange);
    await h.link(sharer, 'Confirm return');
    await sharer.getByText(/came back in acceptable condition/).waitFor();
    await h.button(sharer, 'Confirm return');
    await sharer.getByText('Return confirmed. The loan is closed.').waitFor();
    await sharer.getByRole('heading', {name:'Returned'}).waitFor();
    console.log('US-0064 lendAndReturn passed');

    // AC-22: Niamh reviews the returned loan, rating the item's condition. The form never mentions produce.
    await seeker.goto(exchange);
    await h.link(seeker, 'Review exchange');
    assert.doesNotMatch(await h.main(seeker), /produce/i);
    await seeker.getByRole('group', {name:'Overall experience'}).getByRole('radio', {name:'5 stars'}).check();
    await seeker.getByRole('group', {name:'Condition of the item (optional)'}).getByRole('radio', {name:'4 stars'}).check();
    await seeker.fill('#Input_Feedback', 'Charged and ready to use');
    await h.button(seeker, 'Submit review');
    await seeker.getByText('Review saved.').waitFor();
    await sharer.goto(exchange);
    await h.link(sharer, 'Review exchange');
    assert.equal(await sharer.locator('input[name="Input.ItemCondition"]').count(), 0);
    console.log('US-0064 itemReview passed');

    // AC-5: once returned, Dara deletes the drill after a confirm step. History keeps the title.
    await sharer.goto(h.app + '/Listings/Mine');
    await row.getByRole('link', {name:'Delete listing'}).click();
    await row.getByText('Delete ' + h.quoted(drill) + '? It leaves search and your profile').waitFor();
    await row.getByRole('button', {name:'Delete listing'}).click();
    await sharer.getByText(h.quoted(drill) + ' deleted.').waitFor();
    assert.equal(await row.count(), 0);
    assert.equal(await h.inDiscovery(seeker, drill), false);
    await seeker.goto(exchange);
    assert((await h.main(seeker)).includes(drill));
    console.log('US-0064 deleteListing passed');

    // The wheelbarrow stays out on loan through the suspension that follows.
    const wheelbarrow = 'Lending wheelbarrow';
    const second = await agree(sharer, seeker, h, wheelbarrow);
    await seeker.goto(second.exchange);
    await h.link(seeker, "I've received the item");
    await h.button(seeker, 'Confirm');
    await seeker.getByRole('heading', {name:'On loan'}).waitFor();
    return {title:wheelbarrow, ...second};
}

// AC-16: the lender is suspended. The borrower is told the loan continues, and the lender reaches only that loan.
async function windDown(sharer, seeker, h, loan) {
    await waitForAlert(seeker, h, 'The loan of ' + h.quoted(loan.title) +
        ' continues. Arrange its return with DaraAgrees in the exchange conversation, then report it returned.');
    assert.doesNotMatch(await h.activity(seeker), /suspen|Threatening/i);

    for (const path of ['/Exchanges', '/Listings/Mine', '/Discover', '/Listings/Details/' + loan.listingId]) {
        await sharer.goto(h.app + path);
        await sharer.waitForURL(suspended);
    }
    await h.link(sharer, 'Lent out: ' + loan.title);
    await sharer.waitForURL(loan.exchange);
    await sharer.getByRole('link', {name:'Back to your account'}).waitFor();
    assert.equal(await sharer.locator('header a').count(), 0);
    await h.send(sharer, 'Leave it by the shed, thanks.');

    await seeker.goto(loan.exchange);
    await seeker.getByText('Leave it by the shed, thanks.').waitFor();
    await h.link(seeker, "I've given it back");
    await h.button(seeker, 'Confirm');
    await seeker.getByText('Return reported.').waitFor();

    await sharer.goto(loan.exchange);
    await h.link(sharer, 'Confirm return');
    await h.button(sharer, 'Confirm return');
    // The return closes the loan, and with it the suspended lender's access to the exchange.
    await sharer.waitForURL(suspended);
    await sharer.getByText('Return confirmed. The loan is closed.').waitFor();
    assert.equal(await sharer.getByRole('link', {name:'Lent out: ' + loan.title}).count(), 0);
    await sharer.goto(loan.exchange);
    await sharer.waitForURL(suspended);
    assert.equal(await h.inDiscovery(seeker, loan.title), false);
    console.log('US-0064 suspendedLender passed');
}


module.exports = {lend, windDown};
