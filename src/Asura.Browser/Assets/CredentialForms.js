// Called only in the main frame's isolated world. Inspection returns three bits.
// Preparation returns a closure over the chosen DOM nodes, never their values.
// The closure answers true, false, or "account" when the page has another username.
function credentialForms(origin, kind) {
    const page = document, url = location.href;
    const focused = Object.getOwnPropertyDescriptor(Document.prototype, "activeElement").get;
    const attr = (node, name) => Element.prototype.getAttribute.call(node, name) || "";
    const formProperty = (form, name) =>
        Object.getOwnPropertyDescriptor(HTMLFormElement.prototype, name).get.call(form);
    const words = text => text.slice(0, 1024).replace(/([a-z])([A-Z])/g, "$1 $2")
        .toLowerCase().replace(/[^a-z0-9]+/g, " ");
    const codeHint = /\b(?:t?otp(?:code|\d+)?|[2m]fa|one time (?:code|password|passcode)|passcode|(?:verification|authentication|auth|security|two factor|sms|login) (?:code|token)|two factor authentication|two step verification|authenticator code)\b/;
    const loginHint = /\b(?:log ?in|sign ?in|authenticate|authentication)\b/;
    const accountHint = /\b(?:user ?(?:name|id)|user|e ?mail|login|identifier|account id)\b/;
    const nonLogin = /\b(?:sign ?up|register|registration|create (?:an )?account|forgot password|reset password|change password|new password|confirm password|repeat password|password confirmation|newsletter|subscribe|checkout|payment)\b/;

    function visible(field) {
        if (!field.isConnected || field.ownerDocument !== page ||
            field.closest("[inert], [hidden], [aria-hidden=true]") ||
            !field.checkVisibility({opacityProperty: true, visibilityProperty: true, contentVisibilityAuto: true})) return false;
        const rect = field.getBoundingClientRect();
        const left = Math.max(0, rect.left), right = Math.min(innerWidth, rect.right);
        const top = Math.max(0, rect.top), bottom = Math.min(innerHeight, rect.bottom);
        return right - left >= 8 && bottom - top >= 8 &&
            page.elementFromPoint((left + right) / 2, (top + bottom) / 2) === field;
    }

    function describe(field) {
        const labels = Array.from(field.labels || [], label => label.textContent).join(" ");
        const labelledBy = attr(field, "aria-labelledby").split(/\s+/)
            .map(id => id && page.getElementById(id)?.textContent).join(" ");
        const hint = words([field.id, field.name, field.placeholder, attr(field, "aria-label"), labels, labelledBy].join(" "));
        const tokens = attr(field, "autocomplete").toLowerCase().split(/\s+/);
        const numericCode = /\bcode\b/.test(hint) && !/\b(?:coupon|promo|postal|zip|area|country)\b/.test(hint) &&
            (field.inputMode === "numeric" || ["tel", "number"].includes(field.type)) &&
            field.maxLength >= 4 && field.maxLength <= 8;
        const otp = tokens.includes("one-time-code") || codeHint.test(hint) || numericCode;
        const account = !otp && ["text", "email", "tel"].includes(field.type) &&
            (tokens.includes("username") || tokens.includes("email") || field.type === "email" || accountHint.test(hint));
        const writable = !field.matches(":disabled, [readonly], [aria-disabled=true], [aria-readonly=true]");
        return {field, hint, tokens, otp, account, writable};
    }

    // Check the actual owner, including controls associated by form="...".
    // Use native getters so inputs named "action", "method" etc. cannot shadow them.
    function submission(owner, controls, submitters) {
        if (!(owner instanceof HTMLFormElement)) return [];
        const action = formProperty(owner, "action");
        const method = formProperty(owner, "method");
        const named = controls.some(c => c.field.name);
        function safe(target, verb) {
            if (!URL.canParse(target)) return false;
            const dest = new URL(target);
            return dest.protocol === "https:" && dest.origin === origin && !dest.username && !dest.password &&
                (verb === "post" || (verb === "get" && !named));
        }
        if (!safe(action, method)) return null;
        const signature = [action, method];
        // HTMLFormElement.elements omits image submitters. Include external
        // submitters using the form attribute and every action override.
        for (const submit of submitters) {
            if (submit.form !== owner || !["submit", "image"].includes(submit.type)) continue;
            const target = submit.hasAttribute("formaction") ? submit.formAction : action;
            const verb = submit.hasAttribute("formmethod") ? submit.formMethod : method;
            if (!safe(target, verb)) return null;
            signature.push(submit, target, verb);
        }
        return signature;
    }

    function candidates(owner, controls, active, submitters) {
        const signature = submission(owner, controls, submitters);
        if (!signature) return [];
        const form = owner === page ? page.body : owner;
        const caption = Element.prototype.querySelector.call(form, "legend,h1,h2,h3")?.textContent;
        const button = Element.prototype.querySelector.call(form, "button:not([type]),button[type=submit],input[type=submit]");
        const context = words([attr(form, "id"), attr(form, "name"), attr(form, "aria-label"),
            attr(form, "action"), caption, button?.textContent, button?.value].join(" "));
        const path = words(location.pathname);
        if (nonLogin.test(context) || (nonLogin.test(path) && !loginHint.test(context)) ||
            controls.some(c => c.tokens.includes("new-password") || c.tokens.some(t => t.startsWith("cc-")) ||
                nonLogin.test(c.hint) || /\b(?:cvv|cvc|card number)\b/.test(c.hint))) return [];

        const passwords = controls.filter(c => c.field.type === "password" && !c.otp);
        if (passwords.length > 1) return [];
        const password = passwords[0];
        const text = controls.filter(c => !c.otp && ["text", "email", "tel"].includes(c.field.type));
        let accounts = text.filter(c => c.account);
        // A lone unlabelled text input immediately before a password is a
        // common login pair. Never guess between several or use a search box.
        if (!accounts.length && password && text.length === 1 &&
            controls.indexOf(text[0]) + 1 === controls.indexOf(password) &&
            !/\b(?:search|captcha|coupon|promo|address|phone|code|token|pin)\b/.test(text[0].hint) &&
            text[0].tokens.every(t => ["", "off", "on"].includes(t))) accounts = text;
        const account = accounts.length === 1 ? accounts[0] : null;
        const result = [];
        function add(action, selected) {
            const fields = selected.map(c => c.field);
            const hasFocus = controls.some(c => c.field === active);
            const state = [owner, context, ...signature, ...controls.flatMap(c => [
                c.field, c.field.type, c.field.name, c.field.id, c.field.maxLength,
                c.hint, c.tokens.join(" "), c.writable,
            ])];
            result.push({action, fields, hasFocus, state});
        }

        if (password?.writable && accounts.length <= 1)
            add("password", account ? [password, account] : [password]);
        if (account?.writable && (password || account.tokens.includes("username") ||
            /\b(?:user ?name|login|identifier)\b/.test(account.hint) ||
            loginHint.test(context + " " + path) || /\b(?:continue|next)\b/.test(context)))
            add("username", [account]);

        const codes = controls.filter(c => ["text", "tel", "number", "password"].includes(c.field.type) &&
            !c.account && c !== password);
        const marked = codes.filter(c => c.otp);
        const verification = codeHint.test(context + " " + path);
        if (codes.length >= 4 && codes.length <= 8 && codes.every(c => c.writable && c.field.maxLength === 1) &&
            (marked.length || verification)) {
            add("otp", codes);
        } else if (marked.length === 1 && marked[0].writable && marked[0].field.maxLength !== 1) {
            add("otp", marked);
        } else if (!marked.length && verification && codes.length === 1 && codes[0].writable &&
            !/\b(?:coupon|promo|captcha|search|postal)\b/.test(codes[0].hint)) {
            add("otp", codes);
        }
        return result;
    }

    function scan() {
        if (!isSecureContext || window !== top || document !== page ||
            location.origin !== origin || location.href !== url) return [];
        const active = focused.call(page);
        if (active instanceof HTMLIFrameElement || active instanceof HTMLFrameElement) return [];
        const inputs = page.querySelectorAll("input");
        const submitters = page.querySelectorAll("button,input[type=submit],input[type=image]");
        if (inputs.length > 512 || submitters.length > 512) return [];
        const groups = new Map();
        for (const field of inputs) {
            if (!["text", "password", "email", "tel", "number"].includes(field.type) || !visible(field)) continue;
            const owner = field.form || field.closest("[role=form],dialog,[role=dialog]") || page;
            if (!groups.has(owner)) groups.set(owner, []);
            groups.get(owner).push(describe(field));
        }
        return Array.from(groups, ([owner, controls]) => candidates(owner, controls, active, submitters)).flat();
    }

    function choose(all, action) {
        const matches = all.filter(c => c.action === action);
        if (matches.length === 1) return matches[0];
        const selected = matches.filter(c => c.hasFocus);
        return selected.length === 1 ? selected[0] : null;
    }

    const all = scan();
    if (kind === "inspect")
        return (choose(all, "password") ? 1 : 0) | (choose(all, "username") ? 2 : 0) | (choose(all, "otp") ? 4 : 0);
    const target = choose(all, kind);
    if (!target) return null;

    const before = target.fields.map(field => field.value);
    const same = (a, b) => a.length === b.length && a.every((item, i) => item === b[i]);
    return (value, username) => {
        const now = choose(scan(), kind);
        if (!now || !same(now.fields, target.fields) || !same(now.state, target.state) ||
            !same(before, target.fields.map(field => field.value))) return false;
        const [primary, account] = target.fields;
        let edits = [[primary, value]];
        if (kind === "otp" && !/^[0-9A-Za-z]{4,10}$/.test(value)) return false;
        if (kind === "otp" && target.fields.length > 1) {
            if (!/^\d+$/.test(value) || value.length !== target.fields.length) return false;
            edits = target.fields.map((field, index) => [field, value[index]]);
        } else if (kind === "password" && username && account) {
            if (account.value && account.value !== username) return "account";
            if (!account.value) {
                if (!describe(account).writable) return false;
                edits.unshift([account, username]);
            }
        } else if (kind === "username" && primary.value && primary.value !== value) {
            return "account";
        }
        // Validate every value before changing any control. Notify the site only
        // once both halves of a login have been written. Never focus or submit.
        for (const [field, text] of edits) {
            if (field.maxLength >= 0 && text.length > field.maxLength) return false;
            const sample = page.createElement("input");
            sample.type = field.type;
            sample.value = text;
            if (sample.value !== text) return false;
        }
        for (const [field, text] of edits) field.value = text;
        for (const [field] of edits) field.dispatchEvent(new Event("input", {bubbles: true, composed: true}));
        return true;
    };
}
