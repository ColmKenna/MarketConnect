// Run against disposable development hosts with registration enabled.
// node session-freshness.e2e.cjs <member URL> <Mailpit URL> <sql container id> <sql password>
const { execFileSync } = require('node:child_process');
const { chromium } = require('playwright-core');
const assert = require('node:assert/strict');

const [app, mail, sqlContainer, sqlPassword] = process.argv.slice(2);
const password = 'Example!57Test';
const run = Date.now();

async function register(page, name, alias) {
    const email = alias.toLowerCase() + run + '@example.test';
    await page.goto(app);
    await page.getByText('Create an account', { exact: true }).click();
    for (const [field, value] of Object.entries({
        FullName: name, ProfileName: alias, Email: email, Password: password, ConfirmPassword: password
    })) await page.fill('#Input_' + field, value);
    await page.check('#Input_PrivacyConsent');
    await page.check('#Input_IsAdult');
    await page.getByRole('button', { name: 'Register' }).click();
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

async function login(page, email, target, rememberMe) {
    await page.goto(target);
    await page.fill('#Email', email);
    await page.fill('#Password', password);
    if (rememberMe) await page.check('#RememberMe');
    else await page.uncheck('#RememberMe');
    await page.getByRole('button', { name: 'Sign in', exact: true }).click();
    await page.waitForURL(target + (target === app ? '/' : ''));
}

function rotateMemberSessionInSql(email) {
    if (!/^[a-z0-9]+@example\.test$/.test(email)) throw Error('Unexpected test email format');
    const sql = [
        'DECLARE @sub nvarchar(450);',
        `SELECT @sub = [Id] FROM [IdentityDb].[dbo].[AspNetUsers] WHERE [Email] = N'${email}';`,
        "IF @sub IS NULL THROW 50001, 'Member not found', 1;",
        'UPDATE [IdentityDb].[dbo].[AspNetUsers]',
        '  SET [SessionVersion] = NEWID(),',
        '      [SecurityStamp] = CONVERT(nvarchar(36), NEWID()),',
        '      [ConcurrencyStamp] = CONVERT(nvarchar(36), NEWID())',
        '  WHERE [Id] = @sub;',
        'DELETE FROM [IdentityOperationalDb].[dbo].[PersistedGrants]',
        "  WHERE [SubjectId] = @sub AND [ClientId] = N'marketconnect-member';"
    ].join(' ');

    execFileSync('docker', [
        'exec', sqlContainer, '/opt/mssql-tools18/bin/sqlcmd',
        '-S', 'localhost', '-U', 'sa', '-P', sqlPassword, '-C', '-I', '-b', '-Q', sql
    ], { encoding: 'utf8' });
}

(async () => {
    const hash = process.env.TEST_CERT_HASH;
    const browser = await chromium.launch({
        args: hash ? ['--ignore-certificate-errors-spki-list=' + hash] : []
    });
    try {
        const adaOrdinaryContext = await browser.newContext();
        const adaRememberedContext = await browser.newContext();
        const patContext = await browser.newContext();

        const adaOrdinary = await adaOrdinaryContext.newPage();
        const adaRemembered = await adaRememberedContext.newPage();
        const patPage = await patContext.newPage();

        const adaEmail = await register(adaOrdinary, 'Ada Lovelace', 'AdaLovelace');
        const patEmail = await register(patPage, 'Pat Neighbour', 'PatNeighbour');

        await login(adaOrdinary, adaEmail, app, false);
        await adaOrdinary.getByText('My profile').click();
        const adaProfileUrl = adaOrdinary.url();
        const ordinaryCookie = (await adaOrdinaryContext.cookies(app))
            .find(c => c.name === '__Host-MarketConnect.Member');
        assert(ordinaryCookie, 'Expected member cookie on ordinary context');
        assert.equal(ordinaryCookie.expires, -1);

        await login(adaRemembered, adaEmail, adaProfileUrl, true);
        const rememberedCookie = (await adaRememberedContext.cookies(app))
            .find(c => c.name === '__Host-MarketConnect.Member');
        assert(rememberedCookie, 'Expected member cookie on remembered context');
        assert(rememberedCookie.expires > 0, 'Expected persistent expiry on remembered cookie');

        await login(patPage, patEmail, app, false);
        await patPage.getByText('My profile').click();
        await patPage.getByRole('heading', { name: 'PatNeighbour' }).waitFor();

        rotateMemberSessionInSql(adaEmail);

        // Ordinary browser attempts a protected write and is forced back to MemberLogin without mutating state.
        await adaOrdinary.getByLabel('Private profile').uncheck();
        await adaOrdinary.getByText('Save privacy').click();
        await adaOrdinary.waitForSelector('#Email');
        assert.equal(new URL(adaOrdinary.url()).pathname, '/Account/MemberLogin');

        // Remembered browser attempts a protected navigation and is also forced back to MemberLogin.
        await adaRemembered.goto(adaProfileUrl);
        await adaRemembered.waitForSelector('#Email');
        assert.equal(new URL(adaRemembered.url()).pathname, '/Account/MemberLogin');

        // Pat remains signed in on her protected profile page.
        const patReload = await patPage.reload();
        assert.equal(patReload.status(), 200);
        assert.match(await patPage.innerText('main'), /PatNeighbour/);

        // Ada signs in freshly and verifies her pre-rotation privacy write did not execute.
        await login(adaOrdinary, adaEmail, app, false);
        await adaOrdinary.goto(adaProfileUrl);
        assert(await adaOrdinary.getByLabel('Private profile').isChecked());

        console.log('Two-browser session freshness journey passed');
    } catch (error) {
        for (const context of browser.contexts())
            for (const page of context.pages())
                console.error(new URL(page.url()).pathname, (await page.innerText('body')).slice(0, 350));
        throw error;
    } finally {
        await browser.close();
    }
})();
