const assert = require('node:assert/strict');

// US-0058 · Run with the confirmed, separate owner and reader sessions from the profile journey.
module.exports = async function discover(browser, owner, reader, app, profile) {
    const visitor = await browser.newPage({ignoreHTTPSErrors:true, viewport:{width:375, height:760}});
    for (const page of [visitor, owner, reader]) page.setDefaultTimeout(7500);
    const button = (page, name) => page.getByRole('button', {name, exact:true}).click();
    const link = (page, name) => page.getByRole('link', {name, exact:true}).click();
    const town = 'Maynooth, Kildare';
    const pickup = 'Celbridge, Kildare';

    // AC-1, AC-2
    await reader.goto(profile);
    await button(reader, 'Dismiss');
    await reader.reload();
    assert.equal(await reader.getByText('Set your default search locality').count(), 0);
    await owner.goto(profile);
    await owner.fill('[name=town]', town);
    await button(owner, 'Save location');
    await owner.getByText('Location updated.').waitFor();
    await link(owner, 'My listings');
    await link(owner, 'List an item');
    assert.equal(await owner.inputValue('#Input_Pickup'), town);
    await owner.fill('#Input_Pickup', pickup);
    await owner.fill('#Input_Title', 'Cordless drill');
    await owner.fill('#Input_Description', 'Call 087 123 4567');
    const buffer = await owner.screenshot({clip:{x:0,y:0,width:50,height:50}});
    await owner.setInputFiles('[name=uploads]', {name:'drill.png', mimeType:'image/png', buffer});
    await button(owner, 'Preview listing');
    await owner.getByText(/Remove email addresses/).waitFor();
    await owner.fill('#Input_Description', 'Two batteries included');
    await button(owner, 'Preview listing');
    await owner.getByRole('heading', {name:'Visitor preview'}).waitFor();

    // AC-3, AC-5, AC-6, AC-15
    const staged = await owner.locator('article img').first().getAttribute('src');
    assert.equal((await visitor.request.get(new URL(staged, app).href)).status(), 404);
    await button(owner, 'Publish listing');
    await owner.getByText('Listing published.').waitFor();
    await owner.goto(profile);
    await owner.fill('[name=town]', 'Dublin, Dublin City');
    await button(owner, 'Save location');
    await owner.getByText('Location updated.').waitFor();

    // AC-10, AC-11, AC-12
    await visitor.goto(new URL('/Discover', app).href);
    await visitor.fill('#AreaName', 'Celbr');
    await visitor.locator('#towns option[value="Celbridge, Kildare"]').waitFor({state:'attached'});
    await visitor.fill('#AreaName', pickup);
    await visitor.fill('#Keyword', 'no matching offer');
    await visitor.selectOption('#Radius', '100');
    await visitor.locator('#Keyword').press('Enter');
    await visitor.getByText(/quiet here/).waitFor();
    assert.equal(await visitor.getByText(/Expand search/).count(), 0);
    await visitor.selectOption('#Radius', '10');
    await visitor.fill('#Keyword', 'batteries');
    await visitor.selectOption('#Kind', 'Item');
    await button(visitor, 'Search');
    await visitor.getByText('In your area').waitFor();
    await link(visitor, 'Expand search to 25 km');
    assert.equal(await visitor.inputValue('#Keyword'), 'batteries');
    assert.equal(await visitor.inputValue('#Kind'), 'Item');
    await link(visitor, 'Cordless drill');
    await visitor.getByText('Two batteries included').waitFor();
    const detail = visitor.url();
    assert.doesNotMatch(await visitor.content(), /verified|vouches|\/profiles\/|@example\.test/i);
    assert(await visitor.locator('article img').evaluate(img => img.naturalWidth > 0));
    assert(await visitor.evaluate(() => document.body.scrollWidth <= window.innerWidth));
    await visitor.screenshot({path:'../../artifacts/discover/visitor.png', fullPage:true});

    // AC-13, AC-14, AC-8
    await reader.goto(detail);
    await reader.getByText(/No vouches yet/).waitFor();
    assert.equal(await reader.locator('article a').getAttribute('href'), new URL(profile).pathname);
    await reader.goto(app);
    await link(reader, 'My profile');
    await reader.fill('[name=town]', town);
    await button(reader, 'Save location');
    await reader.getByText('Location updated.').waitFor();
    for (const [member, locality] of [[owner,pickup],[reader,town]]) {
        await member.goto(app + '/Verification');
        await member.fill('[name=locality]', locality);
        await button(member, 'Save residence');
        await member.getByText('Residential locality saved.').waitFor();
    }
    await owner.goto(profile);
    await reader.goto(detail);
    await reader.getByText(/Member distance · About/).waitFor();
    await reader.getByText('In your area').waitFor();
    await reader.screenshot({path:'../../artifacts/discover/member.png', fullPage:true});
    await link(owner, 'My listings');
    await button(owner, 'Mark unavailable');
    await owner.getByText(/Item · Unavailable/).waitFor();
    await visitor.reload();
    await visitor.getByText(/no longer available/).waitFor();
    await reader.goto(profile);
    await reader.getByText(/Item · Unavailable/).waitFor();
    await button(owner, 'Make available');
    await owner.getByText(/Item · Available/).waitFor();

    // AC-4, AC-6, AC-7, AC-9
    await link(owner, 'Share produce');
    await owner.fill('#Input_Title', 'Cooking apples');
    await owner.fill('#Input_Description', 'Fresh from the garden');
    await owner.fill('#Input_Quantity', '2.5');
    await owner.selectOption('#Input_Unit', 'kg');
    await owner.fill('#Input_SpoilBy', await owner.getAttribute('#Input_SpoilBy','min'));
    await button(owner, 'Preview listing');
    await owner.getByText('Expires today').first().waitFor();
    await button(owner, 'Publish listing');
    const apples = owner.locator('article').filter({hasText:'Cooking apples'});
    await link(apples, 'Edit');
    await owner.fill('#Input_Quantity', '1');
    await button(owner, 'Save changes');
    await apples.getByText(/1 kg/).waitFor();
    await link(apples, 'Edit');
    await owner.fill('#Input_Title', 'Garden apples');
    await button(owner, 'Save changes');
    await button(owner, 'Confirm changes');
    await owner.getByText('Garden apples').waitFor();
    await visitor.close();
    console.log('US-0058 Discovery journey passed');
};
