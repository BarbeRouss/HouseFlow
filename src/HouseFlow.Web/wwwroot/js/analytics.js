// Product analytics (#439): PostHog EU, session replay, anonymous sessions.
//
// This module is imported by Services/AnalyticsService.cs ONLY once the visitor accepted (and only on a
// deployment configured with a PostHog key). Nothing here runs, and no PostHog script is requested,
// before that. Design and trade-offs: docs/architecture/adr-001-product-analytics-posthog.md.

const API_HOST = 'https://eu.i.posthog.com';

// Routes carrying a secret in their path or query (OAuth authorisation/consent, invitation link): the
// session replay is paused while one of them is open.
const REPLAY_BLOCKLIST = [{ matching: 'regex', url: '/(fr|en)/(oauth|invitations)(/|$|\\?)' }];

let started = false;

// Campaign parameters kept in the page addresses (#449): the only query parameters allowed through, so the
// PostHog web analytics can tell where visitors come from. Everything else in the query (OAuth `code`/`state`,
// reset or verification tokens, e-mails...) is dropped.
const UTM_KEYS = ['utm_source', 'utm_medium', 'utm_campaign', 'utm_term', 'utm_content'];
const UTM_MAX_LENGTH = 100;

// A campaign value that carries an e-mail address (« @ », also once decoded from %40) is dropped (null); any
// other value is truncated.
function sanitizeUtm(value) {
    if (typeof value !== 'string' || value.indexOf('@') >= 0) return null;
    return value.length > UTM_MAX_LENGTH ? value.substring(0, UTM_MAX_LENGTH) : value;
}

// posthog-js also sends the campaign as plain-text properties (`utm_*`, `$initial_utm_*`, `$session_entry_utm_*`):
// they get the same filter as the addresses.
const UTM_PROPERTY = /^(\$initial_|\$session_entry_)?utm_(source|medium|campaign|term|content)$/;

// Click identifiers posthog-js reads from the address: not campaign parameters, never sent. Best effort: a key
// added by a later posthog-js (array.js is loaded unversioned from the CDN) would go through as is.
const CLICK_ID_PROPERTY = /^(\$initial_|\$session_entry_)?(gclid|gad_source|fbclid|msclkid|dclid|gbraid|wbraid|twclid|li_fat_id|mc_cid|igshid|ttclid|rdt_cid|epik|qclid|sccid|irclid|_kx)$/;

// Keeps only the `utm_*` query parameters (sanitized), removes the fragment and the token segment of an
// invitation link. A value that is not an absolute URL is returned unchanged.
function cleanUrl(value) {
    try {
        const url = new URL(value);
        const kept = new URLSearchParams();
        for (const [name, paramValue] of url.searchParams) {
            const key = name.toLowerCase();
            if (UTM_KEYS.indexOf(key) < 0) continue;
            const clean = sanitizeUtm(paramValue);
            if (clean !== null) kept.append(key, clean);
        }
        url.search = kept.toString();
        url.hash = '';
        url.pathname = cleanPath(url.pathname);
        return url.toString();
    } catch (e) {
        return value;
    }
}

function cleanPath(path) {
    return path.replace(/(\/invitations\/)[^/]+/i, '$1:token');
}

function cleanProperties(props) {
    if (!props || typeof props !== 'object') return;
    for (const key of Object.keys(props)) {
        if (CLICK_ID_PROPERTY.test(key)) {
            delete props[key];
            continue;
        }
        const value = props[key];
        if (UTM_PROPERTY.test(key)) {
            const clean = sanitizeUtm(value);
            if (clean === null) delete props[key];
            else props[key] = clean;
            continue;
        }
        if (typeof value !== 'string') continue;
        if (/^https?:\/\//i.test(value)) props[key] = cleanUrl(value);
        else if (key === '$pathname') props[key] = cleanPath(value);
    }
}

// Runs on EVERY event, whatever the route: a route added later cannot leak a token.
function beforeSend(event) {
    if (!event) return null;
    cleanProperties(event.properties);
    cleanProperties(event.$set);
    cleanProperties(event.$set_once);
    if (event.properties) {
        cleanProperties(event.properties.$set);
        cleanProperties(event.properties.$set_once);
        // Replay: the « meta » records (type 4) hold the page address.
        const snapshot = event.properties.$snapshot_data;
        if (Array.isArray(snapshot)) {
            for (const record of snapshot) {
                if (record && record.type === 4 && record.data && typeof record.data.href === 'string')
                    record.data.href = cleanUrl(record.data.href);
            }
        }
    }
    return event;
}

// The official PostHog snippet (loads array.js from the EU assets host, queues calls until it is there).
function installStub() {
    !function (t, e) {
        var o, n, p, r; e.__SV || (window.posthog = e, e._i = [], e.init = function (i, s, a) {
            function g(t, e) { var o = e.split("."); 2 == o.length && (t = t[o[0]], e = o[1]), t[e] = function () { t.push([e].concat(Array.prototype.slice.call(arguments, 0))) } }
            (p = t.createElement("script")).type = "text/javascript", p.crossOrigin = "anonymous", p.async = !0, p.src = s.api_host.replace(".i.posthog.com", "-assets.i.posthog.com") + "/static/array.js", (r = t.getElementsByTagName("script")[0]).parentNode.insertBefore(p, r);
            var u = e; for (void 0 !== a ? u = e[a] = [] : a = "posthog", u.people = u.people || [], u.toString = function (t) { var e = "posthog"; return "posthog" !== a && (e += "." + a), t || (e += " (stub)"), e }, u.people.toString = function () { return u.toString(1) + ".people (stub)" }, o = "init capture register register_once register_for_session unregister unregister_for_session getFeatureFlag getFeatureFlagPayload isFeatureEnabled reloadFeatureFlags updateEarlyAccessFeatureEnrollment getEarlyAccessFeatures on onFeatureFlags onSessionId getSurveys getActiveMatchingSurveys renderSurvey canRenderSurvey getNextSurveyStep identify setPersonProperties group resetGroups setPersonPropertiesForFlags resetPersonPropertiesForFlags setGroupPropertiesForFlags resetGroupPropertiesForFlags reset get_distinct_id getGroups get_session_id get_session_replay_url alias set_config startSessionRecording stopSessionRecording sessionRecordingStarted captureException loadToolbar get_property getSessionProperty createPersonProfile opt_in_capturing opt_out_capturing has_opted_in_capturing has_opted_out_capturing clear_opt_in_out_capturing debug".split(" "), n = 0; n < o.length; n++)g(u, o[n]);
            e._i.push([i, s, a])
        }, e.__SV = 1)
    }(document, window.posthog || []);
}

export function start(key) {
    // Back from a refusal within the same page view: PostHog is already loaded, switch it back on.
    if (started) {
        window.posthog.opt_in_capturing();
        window.posthog.startSessionRecording();
        return;
    }
    // An opt-out flag left by an earlier refusal would silence PostHog: the visitor's acceptance supersedes it.
    try {
        for (const name of Object.keys(window.localStorage)) {
            if (/^__ph_opt_in_out_/.test(name)) window.localStorage.removeItem(name);
        }
    } catch (e) { }
    installStub();
    window.posthog.init(key, {
        api_host: API_HOST,
        // Anonymous sessions: no person profile, never `identify`.
        person_profiles: 'never',
        persistence: 'localStorage',
        ip: false,
        autocapture: true,
        // Blazor navigates with history.pushState: pageviews on history changes.
        capture_pageview: 'history_change',
        capture_pageleave: true,
        // Nothing typed or displayed leaves the browser in clear (house and device names, notes, e-mails).
        mask_all_text: true,
        mask_all_element_attributes: true,
        // No timing/network records: request URLs may carry personal data in their query.
        capture_performance: false,
        disable_surveys: true,
        session_recording: {
            maskAllInputs: true,
            maskTextSelector: '*',
            recordHeaders: false,
            recordBody: false,
            maskCapturedNetworkRequestFn: function (request) {
                request.name = cleanUrl(request.name);
                return request;
            },
            urlBlocklist: REPLAY_BLOCKLIST,
        },
        before_send: beforeSend,
    });
    started = true;
}

// Refusal or withdrawal: PostHog stops at once and what it stored in the browser is removed. The opt-out flag
// itself stays: PostHog reads it on every call, deleting it would let capturing resume in this page view.
export function stop() {
    if (window.posthog && started) {
        try {
            window.posthog.opt_out_capturing();
            window.posthog.stopSessionRecording();
            window.posthog.reset();
        } catch (e) { }
    }
    try {
        for (const store of [window.localStorage, window.sessionStorage]) {
            for (const key of Object.keys(store)) {
                if (/^(__)?ph_/.test(key) && key.indexOf('opt_in_out') < 0) store.removeItem(key);
            }
        }
    } catch (e) { }
    try {
        for (const cookie of document.cookie.split(';')) {
            const name = cookie.split('=')[0].trim();
            if (/^ph_/.test(name)) document.cookie = name + '=; Max-Age=0; path=/';
        }
    } catch (e) { }
}
