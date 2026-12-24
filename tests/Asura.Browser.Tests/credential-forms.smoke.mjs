// Optional real-renderer check. Run from the repository root with Node 22+:
//   node tests/Asura.Browser.Tests/credential-forms.smoke.mjs
// Set CHROME_PATH to a Chromium executable if needed. No packages, web server,
// existing browser profile, remote debugging port, real website or vault needed.
import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { mkdirSync, mkdtempSync, readFileSync, rmSync } from "node:fs";
import { fileURLToPath } from "node:url";

const read = name => readFileSync(new URL("../../src/Asura.Browser/" + name, import.meta.url), "utf8");
const detector = read("Assets/CredentialForms.js");
const apply = read("CefCredentialField.cs").match(/const string Apply = "([^"]+)";/)[1];
const executable = process.env.CHROME_PATH ?? (process.platform === "darwin"
    ? "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome" : "chromium");
const scratch = new URL("./obj/", import.meta.url);
mkdirSync(scratch, { recursive: true });
const profile = mkdtempSync(fileURLToPath(new URL("credential-fixture-", scratch)));
const browser = spawn(executable, [
    "--headless=new", "--no-first-run", "--no-startup-window", "--no-default-browser-check",
    "--disable-sync", "--disable-background-networking", "--disable-extensions", "--use-mock-keychain",
    "--host-resolver-rules=MAP * ~NOTFOUND", "--remote-debugging-pipe", "--user-data-dir=" + profile,
], { stdio: ["ignore", "ignore", "ignore", "pipe", "pipe"] });

// Chromium reads NUL-delimited JSON from descriptor 3 and writes it to 4.
const pending = new Map();
let sequence = 0, buffer = "", sessionId;
function fail(error) {
    for (const call of pending.values()) call.reject(error);
    pending.clear();
}
const closed = new Promise(resolve => browser.once("close", () => {
    fail(new Error("Chrome exited during the fixture"));
    resolve();
}));
browser.on("error", fail);
browser.stdio[3].on("error", fail);
function command(method, params = {}) {
    const id = ++sequence;
    return new Promise((resolve, reject) => {
        pending.set(id, { resolve, reject });
        browser.stdio[3].write(JSON.stringify({ id, method, params, sessionId }) + "\0");
    });
}
browser.stdio[4].setEncoding("utf8").on("data", data => {
    buffer += data;
    for (let index; (index = buffer.indexOf("\0")) >= 0;) {
        const message = JSON.parse(buffer.slice(0, index));
        buffer = buffer.slice(index + 1);
        if (message.method === "Fetch.requestPaused") {
            command("Fetch.fulfillRequest", {
                requestId: message.params.requestId,
                responseCode: 200,
                responseHeaders: [{ name: "Content-Type", value: "text/html" }],
                body: Buffer.from("<!doctype html><body id=fixture>").toString("base64"),
            }).catch(fail);
        }
        const call = pending.get(message.id);
        if (!call) continue;
        pending.delete(message.id);
        if (message.error) call.reject(new Error(message.error.message));
        else call.resolve(message.result);
    }
});

const origin = "https://identity.example.test";
async function execute(method, params) {
    const { result, exceptionDetails } = await command(method, params);
    if (exceptionDetails) throw new Error(exceptionDetails.exception?.description ?? exceptionDetails.text);
    return result;
}
async function evaluate(expression) {
    return (await execute("Runtime.evaluate", { expression, returnByValue: true })).value;
}
async function render(markup) {
    await evaluate(`
        history.replaceState({}, "", "/login");
        document.body.innerHTML = ${JSON.stringify(markup)};
        window.events = [];
        document.oninput = event => events.push(event.target.id);
        document.onsubmit = event => { event.preventDefault(); events.push("submit"); };
        void 0;
    `);
}
let executionContextId;
async function prepare(kind = "password", expectedOrigin = origin) {
    const result = await execute("Runtime.callFunctionOn", {
        executionContextId, objectGroup: "fixture", functionDeclaration: detector, silent: true,
        arguments: [{ value: expectedOrigin }, { value: kind }],
    });
    return kind === "inspect" ? result.value : result.objectId;
}
async function fill(objectId, value, username) {
    assert.ok(objectId, "Expected a prepared credential target");
    return (await execute("Runtime.callFunctionOn", {
        objectId, functionDeclaration: apply, silent: true, returnByValue: true,
        arguments: username ? [{ value }, { value: username }] : [{ value }],
    })).value;
}
const inspect = () => prepare("inspect");
const values = () => evaluate("Array.from(document.querySelectorAll('input'), field => field.value)");
let checks = 0;
function check(actual, expected, scenario) {
    assert.deepEqual(actual, expected, scenario);
    checks++;
}

const timer = setTimeout(() => fail(new Error("Chrome fixture timed out")), 30000);
try {
    const { targetId } = await command("Target.createTarget", { url: "about:blank" });
    ({ sessionId } = await command("Target.attachToTarget", { targetId, flatten: true }));
    await command("Fetch.enable");
    await command("Page.navigate", { url: origin + "/login" });
    while (!await evaluate("document.body?.id === 'fixture' && document.readyState === 'complete'"))
        await new Promise(resolve => setTimeout(resolve, 10));
    const { frameTree: { frame } } = await command("Page.getFrameTree");
    check(frame.securityOrigin, origin);
    ({ executionContextId } = await command("Page.createIsolatedWorld", {
        frameId: frame.id, worldName: "asura-credential-fill", grantUniveralAccess: false,
    }));

    const login = '<form method=post action=/session><input type=email id=u name=email>' +
        '<input type=password autocomplete=current-password name=p id=p><button>Sign in</button></form>';
    const user = "synthetic@example.test", password = '🔑 "quoted" \\ {test}';
    await render(login);
    check(await inspect(), 3);
    check(await values(), ["", ""]);
    check(await evaluate("document.activeElement.tagName"), "BODY");
    check(await prepare("password", "https://other.example.test"), undefined);
    check(await prepare("otp"), undefined);
    check(await fill(await prepare(), password, user), true);
    check(await values(), [user, password]);
    check(await evaluate("events"), ["u", "p"]);
    check(await evaluate("document.activeElement.tagName"), "BODY");

    await render(login);
    check(await fill(await prepare(), password), true);
    check(await values(), ["", password]);
    await render(login);
    await evaluate('u.value="different@example.test"');
    check(await fill(await prepare(), password, user), "account");
    check(await values(), ["different@example.test", ""]);
    check(await evaluate("events"), []);
    await evaluate('u.value="synthetic@example.test";u.readOnly=true');
    check(await inspect(), 1);
    check(await fill(await prepare(), password, user), true);
    check(await values(), [user, password]);

    await render("<input autocomplete=username><button>Next</button>");
    check(await inspect(), 2);
    check(await fill(await prepare("username"), user), true);
    check(await values(), [user]);
    await render("<input autocomplete=username id=u><button>Next</button>");
    await evaluate('u.value="different@example.test"');
    check(await fill(await prepare("username"), user), "account");
    check(await values(), ["different@example.test"]);
    check(await evaluate("events"), []);
    await render("<input type=password>");
    check(await inspect(), 1);
    check(await fill(await prepare(), password, user), true);
    check(await values(), [password]);
    for (const code of [
        "<label>Verification code<input inputmode=numeric></label>",
        "<input autocomplete=one-time-code type=tel>",
        "<input name=code inputmode=numeric maxlength=6>",
    ]) {
        await render("<form method=post>" + code + "</form>");
        check(await inspect(), 4, code);
        check(await fill(await prepare("otp"), "009231"), true);
        check(await values(), ["009231"]);
    }
    await render("<h2>Two-factor authentication</h2>" + "<input maxlength=1 inputmode=numeric>".repeat(6));
    check(await inspect(), 4);
    check(await fill(await prepare("otp"), "005892"), true);
    check(await values(), [..."005892"]);
    await render("<form method=post><input><input type=password><input autocomplete=one-time-code></form>");
    check(await inspect(), 7);
    check(await fill(await prepare(), password, user), true);
    check(await values(), [user, password, ""]);
    check(await fill(await prepare("otp"), "912836"), true);
    check(await values(), [user, password, "912836"]);

    await render(login + login.replace("id=p", "id=q").replace("id=u", "id=b"));
    check(await inspect(), 0);
    check(await prepare(), undefined);
    await evaluate("q.focus()");
    check(await inspect(), 3);
    check(await fill(await prepare(), password, user), true);
    check(await values(), ["", "", user, password]);
    await render(login + login.replace("current-password", "new-password"));
    check(await inspect(), 3);
    check(await fill(await prepare(), password, user), true);
    check(await values(), [user, password, "", ""]);

    for (const unsafe of [
        "<input type=password hidden>", "<input type=password disabled>", "<input type=password readonly>",
        '<input type=password style="opacity:0">', '<input type=password style="display:none">',
        '<input type=password style="position:fixed;left:-9999px">',
        '<input type=password><div style="position:fixed;inset:0;background:white"></div>',
        '<iframe srcdoc="<input type=password>"></iframe>', "<input type=password autocomplete=new-password>",
        "<form method=post><input type=password><button>Create account</button></form>",
        "<input type=password><input type=password>",
        "<form method=post action=https://other.example.test/auth><input type=password></form>",
        "<form method=post><input type=password><button formaction=https://other.example.test/>Enter</button></form>",
        "<form method=post id=f><input type=password></form><input form=f type=image formaction=https://other.example.test/>",
        "<form method=get><input type=password name=unsafe></form>", "<input type=text>",
        "<input autocomplete=one-time-code><input autocomplete=one-time-code>",
        "<input autocomplete=username><input type=email><input type=password>",
        '<input autocomplete=cc-csc placeholder="Security code">',
    ]) {
        await render(unsafe);
        check(await inspect(), 0, unsafe);
    }

    for (const mutation of [
        "p.outerHTML=p.outerHTML", "u.outerHTML=u.outerHTML", "u.value='other'", "p.value='changed'",
        "p.readOnly=true", "u.type='hidden'", "p.type='text'", "p.style.visibility='hidden'",
        "p.autocomplete='new-password'", "u.form.action='/changed'", "u.form.action='https://other.example.test/'",
        "history.pushState({}, '', '/other')", "document.body.insertAdjacentHTML('beforeend','<input type=password>')",
    ]) {
        await render(login);
        const selected = await prepare();
        await evaluate(mutation);
        const before = await values();
        // "account" is only for a username that was there first. A page that changed is a plain refusal.
        check(await fill(selected, password, user), false, mutation);
        check(await values(), before, mutation);
        check(await evaluate("events"), [], mutation);
    }
    console.log("Passed", checks, "assertions on synthetic HTTPS sign-in forms.");
} finally {
    clearTimeout(timer);
    browser.kill();
    await closed;
    rmSync(profile, { recursive: true, force: true });
}
