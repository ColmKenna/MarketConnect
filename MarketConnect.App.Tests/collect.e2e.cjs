const assert = require('node:assert/strict');

// US-0063 AC-1, AC-2, AC-18 and AC-19. Use the two signed-in M7 sessions.
module.exports = async function confirmProduceHandover(sharer, seeker, {app, pickup, button, link, accept, addDays}) {
    await sharer.goto(app + '/Listings/Mine');
    await link(sharer, 'Share produce');
    await sharer.fill('#Input_Pickup', pickup);
    await sharer.fill('#Input_Title', 'Handover apples');
    await sharer.fill('#Input_Description', 'Fresh from the garden');
    await sharer.fill('#Input_Quantity', '3');
    await sharer.selectOption('#Input_Unit', 'kg');
    await sharer.fill('#Input_SpoilBy', addDays(await sharer.getAttribute('#Input_SpoilBy', 'min'), 5));
    await button(sharer, 'Preview listing');
    await button(sharer, 'Publish listing');
    const row = sharer.locator('article').filter({hasText:'Handover apples'});
    const listing = (await row.getByRole('link', {name:'Edit', exact:true}).getAttribute('href')).split('/').pop();
    await seeker.goto(app + '/Listings/Request/' + listing);
    await seeker.fill('#Purpose', 'For an apple pie');
    await seeker.fill('#From', await seeker.getAttribute('#From', 'min'));
    await seeker.check('input[name=WindowDays][value="7"]');
    await button(seeker, 'Send request');
    await seeker.waitForURL(/\/Requests\/Details\//);
    const exchange = await accept(sharer, new URL(seeker.url()).pathname.split('/').pop());
    await seeker.goto(exchange);
    await link(seeker, 'Propose terms');
    await seeker.fill('#Quantity', '2');
    await button(seeker, 'Propose terms');
    await seeker.getByText('Terms proposed.').waitFor();
    await sharer.goto(exchange);
    await button(sharer, 'Accept terms');
    await sharer.getByText('Terms agreed.').waitFor();

    const size = sharer.viewportSize();
    await sharer.setViewportSize({width:375, height:700});
    const action = sharer.getByRole('link', {name:"I've handed over the produce"});
    await action.press('Enter');
    await sharer.getByRole('link', {name:'Go back'}).press('Enter');
    await sharer.locator('#handover-action:focus').waitFor();
    await action.press('Enter');
    await sharer.getByText(/cannot be cancelled/).waitFor();
    assert(await sharer.evaluate(() => document.documentElement.scrollWidth <= window.innerWidth));
    await sharer.getByRole('button', {name:'Confirm', exact:true}).press('Enter');
    await sharer.getByText(/Waiting for NiamhAgrees/).waitFor();
    await seeker.goto(exchange);
    await seeker.getByText(/DaraAgrees has confirmed/).waitFor();
    assert.equal(await seeker.getByText('Propose a change').count(), 0);
    await sharer.setViewportSize(size);
    console.log('US-0063 confirmProduceHandover passed');

    // AC-5: only the outstanding party can complete. Both retain read-only history.
    await link(seeker, "I've collected the produce");
    await seeker.getByText(/cannot be cancelled/).waitFor();
    await button(seeker, 'Confirm');
    await seeker.getByText('Completed', {exact:true}).waitFor();
    for (const page of [sharer, seeker]) {
        await page.goto(exchange);
        await page.reload();
        await page.getByText('Completed', {exact:true}).waitFor();
        assert.equal(await page.getByText('Cancel exchange').count(), 0);
        assert.doesNotMatch(await page.innerText('main'), /Return by|Return item|no longer active/i);
    }
    await sharer.goto(app + '/Listings/Mine');
    await row.getByText(/Collected/).first().waitFor();
    assert.equal(await row.getByRole('button').count(), 0);
    console.log('US-0063 completeProduceCollection passed');
};
