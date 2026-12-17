// Run from the test project after building the Debug solution.
const { spawn, execFileSync } = require('node:child_process');
const { randomUUID, X509Certificate, createHash } = require('node:crypto');
const { mkdtempSync, readFileSync, rmSync } = require('node:fs');
const { tmpdir } = require('node:os');
const { join } = require('node:path');
const { setTimeout: delay } = require('node:timers/promises');
const { once } = require('node:events');
const { connect } = require('node:net');

const temp = mkdtempSync(join(tmpdir(), 'marketconnect-'));
const containers = [];
const hosts = [];
const env = { ...process.env, ASPNETCORE_ENVIRONMENT: 'Development', DOTNET_ENVIRONMENT: 'Development' };
env.Features__Handover = 'true';
const admin = 'https://localhost:15501';
const app = 'https://localhost:15510';
const password = 'Test!' + randomUUID() + 'A1';
const docker = (...args) => execFileSync('docker', args, { encoding:'utf8' }).trim();

function startContainer(image, ports, ...args) {
    const bindings = ports.flatMap(port => ['-p', '127.0.0.1::' + port]);
    const id = docker('run', '--rm', '-d', ...bindings, ...args, image);
    containers.push(id);
    return ports.map(port => Number(docker('port', id, String(port)).split(':').pop()));
}

async function waitFor(label, ready) {
    for (let i = 0; i < 120; i++) {
        if (hosts.some(host => host.exitCode !== null)) throw Error('A test host exited during startup');
        if (await ready()) return;
        await delay(1000);
    }
    throw Error('Timed out waiting for ' + label);
}

function listening(port) {
    return new Promise(resolve => {
        const socket = connect(port, 'localhost');
        socket.once('connect', () => { socket.destroy(); resolve(true); });
        socket.once('error', () => resolve(false));
    });
}

async function startHost(name, url) {
    const port = Number(new URL(url).port);
    if (await listening(port)) throw Error('Test port already in use: ' + port);
    const project = 'MarketConnect.' + name;
    const host = spawn('dotnet', ['bin/Debug/net11.0/' + project + '.dll', '--urls', url], {
        cwd: join(__dirname, '..', '..', 'src', project), env, stdio: 'inherit'
    });
    hosts.push(host);
    await waitFor(project, () => listening(port));
}

async function run() {
    const cert = join(temp, 'localhost.pem');
    execFileSync('dotnet', ['dev-certs','https','--export-path',cert,'--format','PEM']);
    const key = new X509Certificate(readFileSync(cert)).publicKey.export({ type:'spki', format:'der' });
    env.TEST_CERT_HASH = createHash('sha256').update(key).digest('base64');
    env.NODE_EXTRA_CA_CERTS = cert;
    if (process.platform === 'linux') env.SSL_CERT_FILE = cert;

    const [sql] = startContainer('mcr.microsoft.com/mssql/server:2022-latest', [1433],
        '-e','ACCEPT_EULA=Y','-e','MSSQL_SA_PASSWORD=' + password);
    const [smtp, inbox] = startContainer('axllent/mailpit:v1.27', [1025,8025]);
    await waitFor('SQL Server', () => docker('logs', containers[0]).includes('SQL Server is now ready for client connections'));
    for (const db of ['IdentityDb','IdentityConfigDb','IdentityOperationalDb','MarketConnectDb'])
        env['ConnectionStrings__' + db] = 'Server=127.0.0.1,' + sql + ';Database=' + db +
            ';User Id=sa;Password=' + password + ';TrustServerCertificate=True';
    env.Clients__RazorClientUri = env.Registration__Authority = env.Identity__Authority = admin;
    env.Clients__MemberUri = app;
    env.Clients__BlazorClientUri = 'https://localhost:15502';
    env.Seed__SysAdminPassword = env.Seed__TestUserPassword = password;
    env.Clients__RazorSecret = env.Clients__BlazorSecret = randomUUID();
    env.Clients__MemberSecret = env.Identity__ClientSecret = randomUUID();
    env.Registration__Enabled = 'true';
    env.Registration__MailEndpoint = 'tcp://127.0.0.1:' + smtp;
    env.Logging__LogLevel__Default = 'Warning';
    env.Logging__LogLevel__Duende = 'Warning';
    await startHost('Admin', admin);
    await startHost('App', app);
    const browser = spawn(process.execPath, ['profile.e2e.cjs', app, 'http://127.0.0.1:' + inbox],
        { env, stdio:'inherit' });
    const [code] = await once(browser, 'exit');
    if (code !== 0) throw Error('Profile journey failed');

    const freshness = spawn(process.execPath,
        ['session-freshness.e2e.cjs', app, 'http://127.0.0.1:' + inbox, containers[0], password],
        { env, stdio:'inherit' });
    const [freshnessCode] = await once(freshness, 'exit');
    if (freshnessCode !== 0) throw Error('Session freshness journey failed');

    const request = spawn(process.execPath,
        ['request.e2e.cjs', app, 'http://127.0.0.1:' + inbox, containers[0], password],
        { env, stdio:'inherit' });
    const [requestCode] = await once(request, 'exit');
    if (requestCode !== 0) throw Error('Request journey failed');

    const agree = spawn(process.execPath, ['agree.e2e.cjs', app, 'http://127.0.0.1:' + inbox], { env, stdio:'inherit' });
    const [agreeCode] = await once(agree, 'exit');
    if (agreeCode !== 0) throw Error('Exchange journey failed');
}

run().catch(error => {
    console.error(error.message);
    process.exitCode = 1;
}).finally(() => {
    for (const host of hosts) if (host.exitCode === null) host.kill();
    if (containers.length) docker('rm', '-f', ...containers);
    rmSync(temp, { recursive:true, force:true });
});
