import { UMB_AUTH_CONTEXT as ee } from "@umbraco-cms/backoffice/auth";
import { html as n, css as te, state as k, customElement as ie } from "@umbraco-cms/backoffice/external/lit";
import { UmbLitElement as re } from "@umbraco-cms/backoffice/lit-element";
import { umbConfirmModal as ae } from "@umbraco-cms/backoffice/modal";
const ne = {
  bodySerializer: (e) => JSON.stringify(e, (t, i) => typeof i == "bigint" ? i.toString() : i)
};
function oe({
  onRequest: e,
  onSseError: t,
  onSseEvent: i,
  responseTransformer: a,
  responseValidator: r,
  sseDefaultRetryDelay: d,
  sseMaxRetryAttempts: o,
  sseMaxRetryDelay: s,
  sseSleepFn: l,
  url: y,
  ...u
}) {
  let c;
  const x = l ?? ((p) => new Promise((f) => setTimeout(f, p)));
  return { stream: async function* () {
    let p = d ?? 3e3, f = 0;
    const v = u.signal ?? new AbortController().signal;
    for (; !v.aborted; ) {
      f++;
      const A = u.headers instanceof Headers ? u.headers : new Headers(u.headers);
      c !== void 0 && A.set("Last-Event-ID", c);
      try {
        const S = {
          redirect: "follow",
          ...u,
          body: u.serializedBody,
          headers: A,
          signal: v
        };
        let T = new Request(y, S);
        e && (T = await e(y, S));
        const g = await (u.fetch ?? globalThis.fetch)(T);
        if (!g.ok) throw new Error(`SSE failed: ${g.status} ${g.statusText}`);
        if (!g.body) throw new Error("No body in SSE response");
        const C = g.body.pipeThrough(new TextDecoderStream()).getReader();
        let b = "";
        const H = () => {
          try {
            C.cancel();
          } catch {
          }
        };
        v.addEventListener("abort", H);
        try {
          for (; ; ) {
            const { done: G, value: Q } = await C.read();
            if (G) break;
            b += Q, b = b.replace(/\r\n?/g, `
`);
            const O = b.split(`

`);
            b = O.pop() ?? "";
            for (const Y of O) {
              const X = Y.split(`
`), M = [];
              let q;
              for (const $ of X)
                if ($.startsWith("data:"))
                  M.push($.replace(/^data:\s*/, ""));
                else if ($.startsWith("event:"))
                  q = $.replace(/^event:\s*/, "");
                else if ($.startsWith("id:"))
                  c = $.replace(/^id:\s*/, "");
                else if ($.startsWith("retry:")) {
                  const j = Number.parseInt($.replace(/^retry:\s*/, ""), 10);
                  Number.isNaN(j) || (p = j);
                }
              let D, I = !1;
              if (M.length) {
                const $ = M.join(`
`);
                try {
                  D = JSON.parse($), I = !0;
                } catch {
                  D = $;
                }
              }
              I && (r && await r(D), a && (D = await a(D))), i?.({
                data: D,
                event: q,
                id: c,
                retry: p
              }), M.length && (yield D);
            }
          }
        } finally {
          v.removeEventListener("abort", H), C.releaseLock();
        }
        break;
      } catch (S) {
        if (t?.(S), o !== void 0 && f >= o)
          break;
        const T = Math.min(p * 2 ** (f - 1), s ?? 3e4);
        await x(T);
      }
    }
  }() };
}
const se = (e) => {
  switch (e) {
    case "label":
      return ".";
    case "matrix":
      return ";";
    case "simple":
      return ",";
    default:
      return "&";
  }
}, le = (e) => {
  switch (e) {
    case "form":
      return ",";
    case "pipeDelimited":
      return "|";
    case "spaceDelimited":
      return "%20";
    default:
      return ",";
  }
}, de = (e) => {
  switch (e) {
    case "label":
      return ".";
    case "matrix":
      return ";";
    case "simple":
      return ",";
    default:
      return "&";
  }
}, _ = ({
  allowReserved: e,
  explode: t,
  name: i,
  style: a,
  value: r
}) => {
  if (!t) {
    const s = (e ? r : r.map((l) => encodeURIComponent(l))).join(le(a));
    switch (a) {
      case "label":
        return `.${s}`;
      case "matrix":
        return `;${i}=${s}`;
      case "simple":
        return s;
      default:
        return `${i}=${s}`;
    }
  }
  const d = se(a), o = r.map((s) => a === "label" || a === "simple" ? e ? s : encodeURIComponent(s) : R({
    allowReserved: e,
    name: i,
    value: s
  })).join(d);
  return a === "label" || a === "matrix" ? d + o : o;
}, R = ({
  allowReserved: e,
  name: t,
  value: i
}) => {
  if (i == null)
    return "";
  if (typeof i == "object")
    throw new Error(
      "Deeply-nested arrays/objects aren’t supported. Provide your own `querySerializer()` to handle these."
    );
  return `${t}=${e ? i : encodeURIComponent(i)}`;
}, Z = ({
  allowReserved: e,
  explode: t,
  name: i,
  style: a,
  value: r,
  valueOnly: d
}) => {
  if (r instanceof Date)
    return d ? r.toISOString() : `${i}=${r.toISOString()}`;
  if (a !== "deepObject" && !t) {
    let l = [];
    Object.entries(r).forEach(([u, c]) => {
      l = [...l, u, e ? c : encodeURIComponent(c)];
    });
    const y = l.join(",");
    switch (a) {
      case "form":
        return `${i}=${y}`;
      case "label":
        return `.${y}`;
      case "matrix":
        return `;${i}=${y}`;
      default:
        return y;
    }
  }
  const o = de(a), s = Object.entries(r).map(
    ([l, y]) => R({
      allowReserved: e,
      name: a === "deepObject" ? `${i}[${l}]` : l,
      value: y
    })
  ).join(o);
  return a === "label" || a === "matrix" ? o + s : s;
}, ce = /\{[^{}]+\}/g, ue = ({ path: e, url: t }) => {
  let i = t;
  const a = t.match(ce);
  if (a)
    for (const r of a) {
      let d = !1, o = r.substring(1, r.length - 1), s = "simple";
      o.endsWith("*") && (d = !0, o = o.substring(0, o.length - 1)), o.startsWith(".") ? (o = o.substring(1), s = "label") : o.startsWith(";") && (o = o.substring(1), s = "matrix");
      const l = e[o];
      if (l == null)
        continue;
      if (Array.isArray(l)) {
        i = i.replace(r, _({ explode: d, name: o, style: s, value: l }));
        continue;
      }
      if (typeof l == "object") {
        i = i.replace(
          r,
          Z({
            explode: d,
            name: o,
            style: s,
            value: l,
            valueOnly: !0
          })
        );
        continue;
      }
      if (s === "matrix") {
        i = i.replace(
          r,
          `;${R({
            name: o,
            value: l
          })}`
        );
        continue;
      }
      const y = encodeURIComponent(
        s === "label" ? `.${l}` : l
      );
      i = i.replace(r, y);
    }
  return i;
}, pe = ({
  baseUrl: e,
  path: t,
  query: i,
  querySerializer: a,
  url: r
}) => {
  const d = r.startsWith("/") ? r : `/${r}`;
  let o = (e ?? "") + d;
  t && (o = ue({ path: t, url: o }));
  let s = i ? a(i) : "";
  return s.startsWith("?") && (s = s.substring(1)), s && (o += `?${s}`), o;
};
function V(e) {
  const t = e.body !== void 0;
  if (t && e.bodySerializer)
    return "serializedBody" in e ? e.serializedBody !== void 0 && e.serializedBody !== "" ? e.serializedBody : null : e.body !== "" ? e.body : null;
  if (t)
    return e.body;
}
const he = async (e, t) => {
  const i = typeof t == "function" ? await t(e) : t;
  if (i)
    return e.scheme === "bearer" ? `Bearer ${i}` : e.scheme === "basic" ? `Basic ${btoa(i)}` : i;
}, F = ({
  parameters: e = {},
  ...t
} = {}) => (a) => {
  const r = [];
  if (a && typeof a == "object")
    for (const d in a) {
      const o = a[d];
      if (o == null)
        continue;
      const s = e[d] || t;
      if (Array.isArray(o)) {
        const l = _({
          allowReserved: s.allowReserved,
          explode: !0,
          name: d,
          style: "form",
          value: o,
          ...s.array
        });
        l && r.push(l);
      } else if (typeof o == "object") {
        const l = Z({
          allowReserved: s.allowReserved,
          explode: !0,
          name: d,
          style: "deepObject",
          value: o,
          ...s.object
        });
        l && r.push(l);
      } else {
        const l = R({
          allowReserved: s.allowReserved,
          name: d,
          value: o
        });
        l && r.push(l);
      }
    }
  return r.join("&");
}, fe = (e) => {
  if (!e)
    return "stream";
  const t = e.split(";")[0]?.trim();
  if (t) {
    if (t.startsWith("application/json") || t.endsWith("+json"))
      return "json";
    if (t === "multipart/form-data")
      return "formData";
    if (["application/", "audio/", "image/", "video/"].some((i) => t.startsWith(i)))
      return "blob";
    if (t.startsWith("text/"))
      return "text";
  }
}, ge = (e, t) => t ? !!(e.headers.has(t) || e.query?.[t] || e.headers.get("Cookie")?.includes(`${t}=`)) : !1;
async function be(e) {
  for (const t of e.security ?? []) {
    if (ge(e, t.name))
      continue;
    const i = await he(t, e.auth);
    if (!i)
      continue;
    const a = t.name ?? "Authorization";
    switch (t.in) {
      case "query":
        e.query || (e.query = {}), e.query[a] = i;
        break;
      case "cookie":
        e.headers.append("Cookie", `${a}=${i}`);
        break;
      default:
        e.headers.set(a, i);
        break;
    }
  }
}
const N = (e) => pe({
  baseUrl: e.baseUrl,
  path: e.path,
  query: e.query,
  querySerializer: typeof e.querySerializer == "function" ? e.querySerializer : F(e.querySerializer),
  url: e.url
}), L = (e, t) => {
  const i = { ...e, ...t };
  return i.baseUrl?.endsWith("/") && (i.baseUrl = i.baseUrl.substring(0, i.baseUrl.length - 1)), i.headers = W(e.headers, t.headers), i;
}, me = (e) => {
  const t = [];
  return e.forEach((i, a) => {
    t.push([a, i]);
  }), t;
}, W = (...e) => {
  const t = new Headers();
  for (const i of e) {
    if (!i)
      continue;
    const a = i instanceof Headers ? me(i) : Object.entries(i);
    for (const [r, d] of a)
      if (d === null)
        t.delete(r);
      else if (Array.isArray(d))
        for (const o of d)
          t.append(r, o);
      else d !== void 0 && t.set(
        r,
        typeof d == "object" ? JSON.stringify(d) : d
      );
  }
  return t;
};
class P {
  constructor() {
    this.fns = [];
  }
  clear() {
    this.fns = [];
  }
  eject(t) {
    const i = this.getInterceptorIndex(t);
    this.fns[i] && (this.fns[i] = null);
  }
  exists(t) {
    const i = this.getInterceptorIndex(t);
    return !!this.fns[i];
  }
  getInterceptorIndex(t) {
    return typeof t == "number" ? this.fns[t] ? t : -1 : this.fns.indexOf(t);
  }
  update(t, i) {
    const a = this.getInterceptorIndex(t);
    return this.fns[a] ? (this.fns[a] = i, t) : !1;
  }
  use(t) {
    return this.fns.push(t), this.fns.length - 1;
  }
}
const ye = () => ({
  error: new P(),
  request: new P(),
  response: new P()
}), ve = F({
  allowReserved: !1,
  array: {
    explode: !0,
    style: "form"
  },
  object: {
    explode: !0,
    style: "deepObject"
  }
}), we = {
  "Content-Type": "application/json"
}, K = (e = {}) => ({
  ...ne,
  headers: we,
  parseAs: "auto",
  querySerializer: ve,
  ...e
}), xe = (e = {}) => {
  let t = L(K(), e);
  const i = () => ({ ...t }), a = (u) => (t = L(t, u), i()), r = ye(), d = async (u) => {
    const c = {
      ...t,
      ...u,
      fetch: u.fetch ?? t.fetch ?? globalThis.fetch,
      headers: W(t.headers, u.headers),
      serializedBody: void 0
    };
    c.security && await be(c), c.requestValidator && await c.requestValidator(c), c.body !== void 0 && c.bodySerializer && (c.serializedBody = c.bodySerializer(c.body)), (c.body === void 0 || c.serializedBody === "") && c.headers.delete("Content-Type");
    const x = c, m = N(x);
    return { opts: x, url: m };
  }, o = async (u) => {
    const c = u.throwOnError ?? t.throwOnError, x = u.responseStyle ?? t.responseStyle;
    let m, h;
    try {
      const { opts: p, url: f } = await d(u), v = {
        redirect: "follow",
        ...p,
        body: V(p)
      };
      m = new Request(f, v);
      for (const g of r.request.fns)
        g && (m = await g(m, p));
      const A = p.fetch;
      h = await A(m);
      for (const g of r.response.fns)
        g && (h = await g(h, m, p));
      const S = {
        request: m,
        response: h
      };
      if (h.ok) {
        const g = (p.parseAs === "auto" ? fe(h.headers.get("Content-Type")) : p.parseAs) ?? "json";
        if (h.status === 204 || h.headers.get("Content-Length") === "0") {
          let b;
          switch (g) {
            case "arrayBuffer":
            case "blob":
            case "text":
              b = await h[g]();
              break;
            case "formData":
              b = new FormData();
              break;
            case "stream":
              b = h.body;
              break;
            default:
              b = {};
              break;
          }
          return p.responseStyle === "data" ? b : {
            data: b,
            ...S
          };
        }
        let C;
        switch (g) {
          case "arrayBuffer":
          case "blob":
          case "formData":
          case "text":
            C = await h[g]();
            break;
          case "json": {
            const b = await h.text();
            C = b ? JSON.parse(b) : {};
            break;
          }
          case "stream":
            return p.responseStyle === "data" ? h.body : {
              data: h.body,
              ...S
            };
        }
        return g === "json" && (p.responseValidator && await p.responseValidator(C), p.responseTransformer && (C = await p.responseTransformer(C))), p.responseStyle === "data" ? C : {
          data: C,
          ...S
        };
      }
      const T = await h.text();
      let z;
      try {
        z = JSON.parse(T);
      } catch {
      }
      throw z ?? T;
    } catch (p) {
      let f = p;
      for (const v of r.error.fns)
        v && (f = await v(f, h, m, u));
      if (f = f || {}, c)
        throw f;
      return x === "data" ? void 0 : {
        error: f,
        request: m,
        response: h
      };
    }
  }, s = (u) => (c) => o({ ...c, method: u }), l = (u) => async (c) => {
    const { opts: x, url: m } = await d(c);
    return oe({
      ...x,
      body: x.body,
      method: u,
      onRequest: async (h, p) => {
        let f = new Request(h, p);
        for (const v of r.request.fns)
          v && (f = await v(f, x));
        return f;
      },
      serializedBody: V(x),
      url: m
    });
  };
  return {
    buildUrl: (u) => N({ ...t, ...u }),
    connect: s("CONNECT"),
    delete: s("DELETE"),
    get: s("GET"),
    getConfig: i,
    head: s("HEAD"),
    interceptors: r,
    options: s("OPTIONS"),
    patch: s("PATCH"),
    post: s("POST"),
    put: s("PUT"),
    request: o,
    setConfig: a,
    sse: {
      connect: l("CONNECT"),
      delete: l("DELETE"),
      get: l("GET"),
      head: l("HEAD"),
      options: l("OPTIONS"),
      patch: l("PATCH"),
      post: l("POST"),
      put: l("PUT"),
      trace: l("TRACE")
    },
    trace: s("TRACE")
  };
}, U = xe(K({ baseUrl: "/" }));
class B {
  static configuration(t) {
    return (t?.client ?? U).get({
      security: [{ scheme: "bearer", type: "http" }],
      url: "/umbraco/relewisedashboard/api/v1",
      ...t
    });
  }
  static contentExport(t) {
    return (t?.client ?? U).post({
      security: [{ scheme: "bearer", type: "http" }],
      url: "/umbraco/relewisedashboard/api/v1",
      ...t
    });
  }
}
function J(e) {
  return e.integrationClients.some((t) => t.name === "Behavioral tracker");
}
function Ce(e, t) {
  return e ? t.contentMiddlewareEnabled ? J(t) ? { color: "positive", label: "Enabled" } : { color: "warning", label: "Tracker missing" } : { color: "warning", label: "Middleware missing" } : { color: "default", label: "Not configured" };
}
var $e = Object.defineProperty, Ee = Object.getOwnPropertyDescriptor, E = (e, t, i, a) => {
  for (var r = a > 1 ? void 0 : a ? Ee(t, i) : t, d = e.length - 1, o; d >= 0; d--)
    (o = e[d]) && (r = (a ? o(t, i, r) : o(r)) || r);
  return a && r && $e(t, i, r), r;
};
let w = class extends re {
  constructor() {
    super(...arguments), this.loading = !0, this.exportOperation = null, this.configuration = null, this.configurationError = null, this.configurationHeading = "Configuration unavailable", this.result = null, this.exportError = null, this.expandedMappings = /* @__PURE__ */ new Set(), this.expandedProviders = /* @__PURE__ */ new Set(), this.docs = "https://github.com/Relewise/relewise-integrations-umbraco/blob/HEAD/docs/", this.logoUrl = new URL("data:image/svg+xml,%3csvg%20width='324'%20height='46'%20viewBox='0%200%20324%2046'%20fill='none'%20xmlns='http://www.w3.org/2000/svg'%3e%3cpath%20d='M38.2293%201.77344H7.08823C3.17352%201.77344%200%204.81893%200%208.57575V38.4606C0%2042.2174%203.17352%2045.2629%207.08823%2045.2629H38.2293C42.1441%2045.2629%2045.3176%2042.2174%2045.3176%2038.4606V8.57575C45.3176%204.81893%2042.1441%201.77344%2038.2293%201.77344Z'%20fill='%233764E4'/%3e%3cpath%20fill-rule='evenodd'%20clip-rule='evenodd'%20d='M22.6599%2016.5977C23.4483%2016.5977%2024.0875%2017.2281%2024.0875%2018.0059V28.7531C24.0875%2029.5307%2023.4483%2030.1612%2022.6599%2030.1612C21.8714%2030.1612%2021.2322%2029.5307%2021.2322%2028.7531V18.0059C21.2322%2017.2281%2021.8714%2016.5977%2022.6599%2016.5977Z'%20fill='%23FFD93B'/%3e%3cpath%20fill-rule='evenodd'%20clip-rule='evenodd'%20d='M22.6597%2014.4574C17.664%2014.4574%2013.6141%2018.452%2013.6141%2023.3795C13.6141%2028.3071%2017.664%2032.3017%2022.6597%2032.3017C27.6554%2032.3017%2031.7052%2028.3071%2031.7052%2023.3795C31.7052%2018.452%2027.6554%2014.4574%2022.6597%2014.4574ZM9.04565%2023.3795C9.04565%2015.9632%2015.1408%209.95117%2022.6597%209.95117C30.1784%209.95117%2036.2736%2015.9632%2036.2736%2023.3795C36.2736%2030.7958%2030.1784%2036.8079%2022.6597%2036.8079C15.1408%2036.8079%209.04565%2030.7958%209.04565%2023.3795Z'%20fill='white'/%3e%3cpath%20fill-rule='evenodd'%20clip-rule='evenodd'%20d='M45.3193%2014.4574C42.9203%2014.4574%2040.6196%2015.3974%2038.9232%2017.0706C37.2268%2018.7438%2036.2738%2021.0132%2036.2738%2023.3795C36.2738%2025.7458%2037.2268%2028.0152%2038.9232%2029.6885C40.6196%2031.3617%2042.9203%2032.3017%2045.3193%2032.3017V36.8079C41.7086%2036.8079%2038.2459%2035.3931%2035.6928%2032.8748C33.1397%2030.3565%2031.7053%2026.941%2031.7053%2023.3795C31.7053%2019.8181%2033.1397%2016.4026%2035.6928%2013.8842C38.2459%2011.366%2041.7086%209.95117%2045.3193%209.95117V14.4574Z'%20fill='white'/%3e%3cpath%20fill-rule='evenodd'%20clip-rule='evenodd'%20d='M0%209.95117C3.61068%209.95117%207.07335%2011.366%209.62645%2013.8842C12.1796%2016.4026%2013.6139%2019.8181%2013.6139%2023.3795C13.6139%2026.941%2012.1796%2030.3565%209.62645%2032.8748C7.07335%2035.3931%203.61068%2036.8079%200%2036.8079V32.3017C2.399%2032.3017%204.69966%2031.3617%206.39605%2029.6885C8.09242%2028.0152%209.04542%2025.7458%209.04542%2023.3795C9.04542%2021.0132%208.09242%2018.7438%206.39605%2017.0706C4.69966%2015.3974%202.399%2014.4574%200%2014.4574V9.95117Z'%20fill='white'/%3e%3cpath%20d='M28.4097%2041.2579L24.6691%2033.4848L28.7978%2031.5527L32.5384%2039.3315C32.5981%2039.4545%2032.6323%2039.588%2032.6393%2039.7243C32.6464%2039.8605%2032.6261%2039.9967%2032.5794%2040.1251C32.5327%2040.2534%2032.4605%2040.3713%2032.3672%2040.472C32.2739%2040.5727%2032.1613%2040.6541%2032.0359%2040.7115L29.8144%2041.7536C29.5615%2041.8712%2029.2714%2041.8851%2029.008%2041.7921C28.7447%2041.6992%2028.5296%2041.5071%2028.4097%2041.2579Z'%20fill='white'/%3e%3cpath%20fill-rule='evenodd'%20clip-rule='evenodd'%20d='M27.7132%2018.7949C28.5016%2018.7949%2029.1408%2019.4254%2029.1408%2020.2031V23.1772C29.1408%2023.9549%2028.5016%2024.5853%2027.7132%2024.5853C26.9247%2024.5853%2026.2855%2023.9549%2026.2855%2023.1772V20.2031C26.2855%2019.4254%2026.9247%2018.7949%2027.7132%2018.7949Z'%20fill='%2353CF78'/%3e%3cpath%20fill-rule='evenodd'%20clip-rule='evenodd'%20d='M17.6067%2020.4844C18.3951%2020.4844%2019.0343%2021.1148%2019.0343%2021.8926V24.8666C19.0343%2025.6443%2018.3951%2026.2748%2017.6067%2026.2748C16.8182%2026.2748%2016.179%2025.6443%2016.179%2024.8666V21.8926C16.179%2021.1148%2016.8182%2020.4844%2017.6067%2020.4844Z'%20fill='%23FFBDD7'/%3e%3cpath%20fill-rule='evenodd'%20clip-rule='evenodd'%20d='M5.20803%2018.625C5.9965%2018.625%206.63567%2019.2555%206.63567%2020.0331V23.0072C6.63567%2023.7849%205.9965%2024.4154%205.20803%2024.4154C4.41957%2024.4154%203.7804%2023.7849%203.7804%2023.0072V20.0331C3.7804%2019.2555%204.41957%2018.625%205.20803%2018.625Z'%20fill='%2353CF78'/%3e%3cpath%20fill-rule='evenodd'%20clip-rule='evenodd'%20d='M40.4876%2022.0059C41.2761%2022.0059%2041.9152%2022.6363%2041.9152%2023.414V26.3881C41.9152%2027.1658%2041.2761%2027.7963%2040.4876%2027.7963C39.6991%2027.7963%2039.0599%2027.1658%2039.0599%2026.3881V23.414C39.0599%2022.6363%2039.6991%2022.0059%2040.4876%2022.0059Z'%20fill='%23FFBDD7'/%3e%3cpath%20d='M72.733%2022.016H83.5122C87.6681%2022.016%2090.6551%2019.136%2090.6551%2015.168C90.6551%2011.52%2087.7979%208.76799%2083.5771%208.76799H72.733V22.016ZM100.72%2045.184H90.9798L81.9538%2028.928H72.733V45.184H64.1615V1.664H83.5771C93.1876%201.664%2099.4214%206.464%2099.4214%2015.04C99.4214%2021.312%2095.5902%2025.6%2090.3304%2027.584L100.72%2045.184ZM135.595%2031.296H110.725C111.309%2036.032%20114.751%2038.72%20119.101%2038.72C122.543%2038.72%20125.205%2037.12%20126.764%2034.56H135.141C133.192%2041.344%20127.024%2045.696%20118.907%2045.696C109.101%2045.696%20102.218%2038.912%20102.218%2029.248C102.218%2019.584%20109.491%2012.608%20119.101%2012.608C128.777%2012.608%20135.79%2019.648%20135.79%2029.248C135.79%2029.952%20135.725%2030.656%20135.595%2031.296ZM110.79%2026.304H127.024C126.439%2022.144%20122.998%2019.648%20118.972%2019.648C114.946%2019.648%20111.634%2022.08%20110.79%2026.304ZM149.127%2045.184H140.945V1.664H149.127V45.184ZM187.72%2031.296H162.85C163.435%2036.032%20166.876%2038.72%20171.227%2038.72C174.669%2038.72%20177.331%2037.12%20178.889%2034.56H187.266C185.318%2041.344%20179.149%2045.696%20171.032%2045.696C161.227%2045.696%20154.344%2038.912%20154.344%2029.248C154.344%2019.584%20161.617%2012.608%20171.227%2012.608C180.902%2012.608%20187.915%2019.648%20187.915%2029.248C187.915%2029.952%20187.85%2030.656%20187.72%2031.296ZM162.915%2026.304H179.149C178.565%2022.144%20175.123%2019.648%20171.097%2019.648C167.071%2019.648%20163.759%2022.08%20162.915%2026.304ZM227.639%2045.184H220.106L213.418%2025.344H213.223L206.275%2045.184H198.808L189.197%2013.184H197.704L203.743%2033.92H203.872L210.756%2013.184H216.535L223.093%2034.112H223.158L229.457%2013.184H237.769L227.639%2045.184ZM245.926%209.21599C243.394%209.21599%20241.251%207.10399%20241.251%204.608C241.251%202.176%20243.394%200%20245.926%200C248.459%200%20250.602%202.176%20250.602%204.608C250.602%207.10399%20248.459%209.21599%20245.926%209.21599ZM249.952%2045.184H241.77V13.184H249.952V45.184ZM284.783%2022.848H277.056C276.212%2020.16%20273.679%2018.88%20269.653%2018.88C266.147%2018.88%20263.484%2019.904%20263.484%2022.144C263.484%2028.288%20285.433%2022.016%20285.433%2035.008C285.433%2041.792%20278.744%2045.696%20270.043%2045.696C262.316%2045.696%20255.692%2042.944%20254.783%2035.2H262.77C263.874%2038.4%20266.407%2039.488%20270.433%2039.488C274.653%2039.488%20277.316%2038.144%20277.316%2035.84C277.316%2029.376%20255.238%2035.84%20255.238%2022.976C255.238%2016.832%20260.757%2012.608%20270.173%2012.608C277.51%2012.608%20284.004%2015.68%20284.783%2022.848ZM321.903%2031.296H297.033C297.617%2036.032%20301.059%2038.72%20305.41%2038.72C308.851%2038.72%20311.514%2037.12%20313.072%2034.56H321.449C319.501%2041.344%20313.332%2045.696%20305.215%2045.696C295.41%2045.696%20288.526%2038.912%20288.526%2029.248C288.526%2019.584%20295.799%2012.608%20305.41%2012.608C315.085%2012.608%20322.098%2019.648%20322.098%2029.248C322.098%2029.952%20322.033%2030.656%20321.903%2031.296ZM297.098%2026.304H313.332C312.747%2022.144%20309.306%2019.648%20305.28%2019.648C301.254%2019.648%20297.942%2022.08%20297.098%2026.304Z'%20fill='%233764E4'/%3e%3c/svg%3e", import.meta.url).href;
  }
  connectedCallback() {
    super.connectedCallback(), this.loadConfiguration();
  }
  disconnectedCallback() {
    this.request?.abort(), this.exportOperation = null, super.disconnectedCallback();
  }
  async loadConfiguration() {
    this.request?.abort();
    const e = this.request = new AbortController();
    this.loading = !0, this.configuration = null, this.configurationError = null;
    try {
      const t = await B.configuration({ signal: e.signal });
      if (e.signal.aborted)
        return;
      if (!t.response)
        throw new Error("No configuration response");
      if (!t.response.ok) {
        this.configurationHeading = t.response.status === 401 || t.response.status === 403 ? "Access required" : "Configuration unavailable", this.configurationError = t.response.status === 401 ? "Your session has expired. Sign in to Umbraco and try again." : t.response.status === 403 ? "Your account does not have permission to access the Relewise dashboard API." : "Could not load the integration settings. Try again or check the application logs.";
        return;
      }
      const i = t.data;
      if (i && "factoryFailed" in i) {
        const a = i;
        this.configurationHeading = a.integrationRegistered === !1 ? "Integration not registered" : "Configuration needs attention", this.configurationError = a.errorMessage ?? "Check the Relewise registration and application logs.";
        return;
      }
      if (!i)
        throw new Error("Empty configuration response");
      this.configuration = i;
    } catch {
      e.signal.aborted || (this.configurationHeading = "Configuration unavailable", this.configurationError = "Could not load the integration settings. Try again or check the application logs.");
    } finally {
      e.signal.aborted || (this.loading = !1);
    }
  }
  get exporting() {
    return this.exportOperation !== null;
  }
  get canExport() {
    return !this.loading && !this.exporting && !!this.configuration?.mappings.some((e) => e.export);
  }
  async exportEntities(e = !1) {
    if (!this.canExport)
      return;
    this.exportOperation = e ? "cleanup" : "full", this.result = null, this.exportError = null;
    const t = this.request = new AbortController();
    try {
      const i = await B.contentExport({ query: { permanentlyDelete: e }, signal: t.signal });
      if (t.signal.aborted)
        return;
      if (!i.response?.ok)
        throw new Error("Export request failed");
      this.result = `${e ? "Export and cleanup" : "Full export"} completed at ${(/* @__PURE__ */ new Date()).toLocaleTimeString()}.`;
    } catch {
      t.signal.aborted || (this.exportError = `${e ? "Export and cleanup" : "Full export"} could not be completed. Some changes may already have been applied in Relewise. Check the application logs before retrying.`);
    } finally {
      t.signal.aborted || (this.exportOperation = null);
    }
  }
  cleanupMappings() {
    return this.configuration?.mappings.filter((e) => e.export && e.synchronizeLifecycle && !e.parentDocumentTypeAlias) ?? [];
  }
  externallyManagedMappings() {
    return this.configuration?.mappings.filter((e) => e.export && !e.synchronizeLifecycle && !e.parentDocumentTypeAlias) ?? [];
  }
  async confirmCleanup() {
    if (!(!this.canExport || !this.cleanupMappings().length)) {
      try {
        await ae(this, {
          headline: "Export and permanently delete missing entities?",
          content: n`<p>This exports all mapped published data, then permanently deletes missing entities with source-node metadata and an eligible mapping listed below.</p>
                    <p>Eligible document types: <strong>${this.cleanupMappings().map((e) => e.documentTypeAlias).join(", ")}</strong>.</p>
                    <p>Externally managed entities are retained. Child Variants are refreshed with their Product.</p>
                    <p>Deletion in Relewise cannot be undone through Umbraco's Recycle Bin.</p>`,
          color: "danger",
          confirmLabel: "Export and permanently delete",
          cancelLabel: "Cancel"
        });
      } catch {
        return;
      }
      await this.exportEntities(!0);
    }
  }
  renderViewStatus(e, t) {
    const { color: i, label: a } = Ce(e, t);
    return n`<uui-tag color=${i}>${a}</uui-tag>`;
  }
  renderOverview(e) {
    const t = e.mappings.filter((r) => r.export).length, i = e.mappings.some((r) => r.trackViews), a = e.connection?.datasetId ? `https://my.relewise.com/${encodeURIComponent(e.connection.datasetId)}` : null;
    return n`<uui-box class="integration-overview" headline="Relewise integration">
            <div class="integration-header">
                <img class="relewise-logo" src=${this.logoUrl} alt="Relewise" width="194" />
                <div class="integration-links">
                    <a href="https://github.com/Relewise/relewise-integrations-umbraco#getting-started" target="_blank" rel="noopener noreferrer" aria-label="Configuration guide (opens in a new tab)">Configuration guide <span aria-hidden="true">↗</span></a>
                    ${a ? n`<uui-button href=${a} target="_blank" rel="noopener noreferrer" look="primary" label="Open in My Relewise (opens in a new tab)">Open in My Relewise <span aria-hidden="true">↗</span></uui-button>` : ""}
                </div>
            </div>
            <p class="intro">Review entity mappings, search routing and automatic updates for this site.</p>
            <dl class="overview">
                <div><dt>Dataset ID</dt><dd class="identifier">${e.connection?.datasetId ?? "Unavailable"}</dd></div>
                <div><dt>Server</dt><dd>${e.connection?.serverUrl ?? "Relewise default server"}</dd></div>
                <div><dt>Automatic indexing</dt><dd><uui-tag color=${t ? "positive" : "default"}>${t ? "Configured" : "No exported mappings"}</uui-tag></dd></div>
                <div><dt>Automatic view tracking</dt><dd>${this.renderViewStatus(i, e)}</dd></div>
                <div><dt>Default published-content search</dt><dd>${e.defaultPublishedContentProviderAlias ?? "No Relewise default configured"}</dd></div>
            </dl>
            ${i && !e.contentMiddlewareEnabled ? n`<p role="status">Automatic views require the tracking middleware. See <a href=${this.docs + "entity-mapping.md"} target="_blank" rel="noopener noreferrer">tracking setup</a>.</p>` : ""}
        </uui-box>`;
  }
  toggleMapping(e) {
    const t = new Set(this.expandedMappings);
    t.has(e) ? t.delete(e) : t.add(e), this.expandedMappings = t;
  }
  renderMappingDetails(e) {
    return n`<div class="configuration-details" role="region" aria-label=${`Mapping details for ${e.documentTypeAlias}`}>
            <div class="configuration-details-grid">
                <section><h3>Fields</h3>
                    ${e.autoMap ? n`<p>AutoMap converts supported published properties into Data fields using automatic converter selection.</p>` : ""}
                    ${e.fields.length ? n`<div class="table-scroll"><uui-table aria-label=${`Field mappings for ${e.documentTypeAlias}`}>
                        <uui-table-head>
                            <uui-table-head-cell>Source</uui-table-head-cell>
                            <uui-table-head-cell>Relewise destination</uui-table-head-cell>
                            <uui-table-head-cell>Conversion</uui-table-head-cell>
                        </uui-table-head>
                        ${e.fields.map((t) => n`<uui-table-row>
                            <uui-table-cell><code>${t.sourcePropertyAlias}</code></uui-table-cell>
                            <uui-table-cell><code>${t.destination}</code></uui-table-cell>
                            <uui-table-cell>${t.conversion}</uui-table-cell>
                        </uui-table-row>`)}
                    </uui-table></div>` : e.autoMap ? "" : e.customMapper ? n`<p>Application fields are supplied by the custom mapper.</p>` : e.synchronizeLifecycle ? n`<p>Uses the integration's built-in defaults, including the document name as DisplayName. No explicit fields are configured.</p>` : n`<p>No application fields are configured. Source metadata is still maintained; existing entity fields are retained.</p>`}
                    ${e.export ? "" : n`<p>Export is not configured for this mapping; these settings do not send entity updates.</p>`}
                </section>
                <section><h3>Relationships</h3>
                    ${e.relationships.length ? n`<ul>${e.relationships.map((t) => n`<li>${t}</li>`)}</ul>` : n`<p>No declarative relationships are configured.</p>`}
                </section>
                <section><h3>Custom mapping</h3>
                    ${e.customMapperTypeName ? n`<p><code>${e.customMapperTypeName}</code></p>` : ""}
                    ${e.legacyMapper ? n`<p>A legacy Content mapper supplies application fields through the compatibility API.</p>` : e.customMapper ? n`<p>A custom entity mapper runs after automatic or explicit fields and configured relationships.</p>` : n`<p>No custom entity mapper is configured.</p>`}
                    ${e.customMapper ? n`<p>Custom mapper output is determined during export.</p>` : ""}
                </section>
                <section><h3>Entity updates</h3>
                    <dl class="overview">
                        <div><dt>Delta updates</dt>
                            <dd>${e.clearOnDeltaUpdates ? "Clear and replace" : "Replace provided properties"}</dd>
                        </div>
                        <div><dt>Full rebuilds</dt>
                            <dd>${e.clearOnFullRebuilds ? "Clear and replace" : "Replace provided properties"}</dd>
                        </div>
                    </dl>
                    <p>Replace provided properties retains omitted fields.
                        Clear and replace removes omitted built-in properties and Data.</p>
                    ${e.legacyMapper ? n`<p>For this legacy Content mapper, the <code>UpdateKind</code> on its returned update
                            takes precedence over the mapping policy shown above.
                            An explicit <code>ExportContent.UpdateKind</code> is passed to the mapper.</p>` : e.entityType === "Content" ? n`<p>An explicit <code>ExportContent.UpdateKind</code> overrides this policy
                                for selected Content exports.</p>` : ""}
                    ${e.parentDocumentTypeAlias ? n`<p>Applies to Variant fields independently of the parent Product's update policy.</p>` : ""}
                </section>
                <section><h3>Publication and removal</h3>
                    ${e.parentDocumentTypeAlias ? e.synchronizeLifecycle ? n`<p>Variants are exported with their parent Product.
                                Missing Variants are removed because both mappings synchronize lifecycle.</p>` : n`<p>Variants are exported with their parent Product. Missing Variants are retained
                                because lifecycle synchronization is disabled on this mapping or its parent Product.</p>` : e.synchronizeLifecycle ? n`<p>Umbraco manages availability and removal in Relewise, following publication, unpublication and deletion of the source document.</p>` : n`<p>Umbraco updates entity data but does not enable, disable or delete the entity. These actions remain under external control.</p>`}
                </section>
            </div>
        </div>`;
  }
  renderMappings(e) {
    return n`<uui-box headline="Entity mappings">
            <p>Published data is exported using these mappings. IDs are shared by export, entity references and tracking.</p>
            ${e.mappings.length ? n`<div class="table-scroll"><table class="configuration-table" aria-label="Entity mappings">
                <thead><tr>
                    <th scope="col">Document type alias</th>
                    <th scope="col">Relewise entity</th>
                    <th scope="col">ID source</th>
                    <th scope="col">Automatic indexing</th>
                    <th scope="col">Automatic view tracking</th>
                    <th scope="col"><span class="visually-hidden">Mapping details</span></th>
                </tr></thead>
                <tbody>${e.mappings.map((t) => {
      const i = this.expandedMappings.has(t.documentTypeAlias), a = `configuration-details-${encodeURIComponent(t.documentTypeAlias)}`;
      return n`<tr>
                        <th scope="row"><code>${t.documentTypeAlias}</code></th>
                        <td>${t.parentDocumentTypeAlias ? n`Variant of Product<br /><small>Parent: ${t.parentDocumentTypeAlias}</small>` : t.entityType}</td>
                        <td>${t.idSource}</td>
                        <td><uui-tag color=${t.export ? "positive" : "default"}>${t.export ? "Configured" : "Not configured"}</uui-tag></td>
                        <td>${this.renderViewStatus(t.trackViews, e)}</td>
                        <td><button class="detail-toggle" type="button" aria-label=${`${i ? "Hide" : "Show"} mapping details for ${t.documentTypeAlias}`} aria-expanded=${i} aria-controls=${a} @click=${() => this.toggleMapping(t.documentTypeAlias)}>${i ? "Hide details" : "Details"}</button></td>
                    </tr>
                    <tr ?hidden=${!i}><td colspan="6" id=${a}>${i ? this.renderMappingDetails(t) : ""}</td></tr>`;
    })}</tbody>
            </table></div>` : n`<p>No entity mappings are configured.</p>`}
            <p><a href=${this.docs + "entity-mapping.md"} target="_blank" rel="noopener noreferrer" aria-label="Entity mapping guide (opens in a new tab)">Entity mapping guide <span aria-hidden="true">↗</span></a></p>
        </uui-box>`;
  }
  toggleProvider(e) {
    const t = new Set(this.expandedProviders);
    t.has(e) ? t.delete(e) : t.add(e), this.expandedProviders = t;
  }
  renderProviderDetails(e) {
    const t = e.entityType === "Content" && e.documentTypeAliases.length === 0;
    return n`<div class="configuration-details" role="region" aria-label=${`Provider details for ${e.alias}`}>
            <dl class="provider-details-grid">
                <div><dt>Document type aliases</dt>
                    <dd>${e.resolvedDocumentTypeAliases.length ? n`<code>${e.resolvedDocumentTypeAliases.join(", ")}</code>` : "No exported document types."}
                        ${t ? n`<p>Includes all exported Content mappings.</p>` : ""}
                    </dd>
                </div>
                <div><dt>Published Umbraco page</dt>
                    <dd>${e.requirePublishedPage ? "Required." : "Optional. Products without a published page may be returned; the caller must handle missing pages."}</dd>
                </div>
                <div><dt>Displayed at location</dt>
                    <dd><code>${e.displayedAtLocation}</code>
                        <p>${e.usesFallbackLocation ? "Uses the integration's fallback label." : "Uses an explicitly configured label."}</p>
                    </dd>
                </div>
                <div><dt>Request customization</dt>
                    <dd>${e.customRequest ? "Configured. It may change filters, currency and analytics location for each execution." : "Not configured."}</dd>
                </div>
                <div><dt>Segment-specific queries</dt><dd>${e.ignoreSegments ? "Ignore segment selection and execute the ordinary query." : "Reject segment-specific queries."}</dd></div>
            </dl>
        </div>`;
  }
  renderSearch(e) {
    return e.searchConfigured ? n`<uui-box headline="Search providers">
            <p>Search providers query the same Relewise Dataset. Umbraco Search handles indexing independently of the named query providers.</p>
            ${e.searchProviders.length ? n`<div class="table-scroll"><table class="configuration-table" aria-label="Search providers">
                <thead><tr>
                    <th scope="col">Provider alias</th>
                    <th scope="col">Entity</th>
                    <th scope="col">Document type aliases</th>
                    <th scope="col">Default published-content search</th>
                    <th scope="col"><span class="visually-hidden">Provider details</span></th>
                </tr></thead>
                <tbody>${e.searchProviders.map((t) => {
      const i = this.expandedProviders.has(t.alias), a = `provider-details-${encodeURIComponent(t.alias)}`, r = e.defaultPublishedContentProviderAlias === t.alias;
      return n`<tr>
                        <th scope="row"><code>${t.alias}</code></th>
                        <td>${t.entityType}</td>
                        <td>${t.entityType === "Content" && t.documentTypeAliases.length === 0 ? "All exported Content types" : n`<code>${t.resolvedDocumentTypeAliases.join(", ")}</code>`}</td>
                        <td><uui-tag color=${r ? "positive" : "default"}>${r ? "Default" : "Named only"}</uui-tag></td>
                        <td><button class="detail-toggle" type="button" aria-label=${`${i ? "Hide" : "Show"} provider details for ${t.alias}`} aria-expanded=${i} aria-controls=${a} @click=${() => this.toggleProvider(t.alias)}>${i ? "Hide details" : "Details"}</button></td>
                    </tr>
                    <tr ?hidden=${!i}><td colspan="5" id=${a}>${i ? this.renderProviderDetails(t) : ""}</td></tr>`;
    })}</tbody>
            </table></div>` : n`<p>No Relewise search providers are configured. Indexing and tracking can still be used.</p>`}
            ${e.defaultPublishedContentProviderAlias ? "" : n`<p>Ordinary published-content queries retain the site's existing search provider.</p>`}
            <p><a href=${this.docs + "search.md"} target="_blank" rel="noopener noreferrer" aria-label="Search provider guide (opens in a new tab)">Search provider guide <span aria-hidden="true">↗</span></a></p>
            <aside class="index-statistics-note" role="note" aria-label="Index statistics in Umbraco">
                <uui-icon name="icon-info" aria-hidden="true"></uui-icon>
                <div>
                    <p>Please note: Umbraco's Search dashboard shows stored entity counts for the configured mappings,
                        including disabled entities. Variants are included in their Product, and translations are counted once.
                        Counts are cached for 30 seconds. “Healthy” confirms read access, not export freshness or search readiness.
                        If metadata cannot be read, the status is “Unknown” and the count is 0; this does not indicate an empty Dataset.</p>
                    <a href="/umbraco/section/settings/workspace/search-root">Open Umbraco Search dashboard</a>
                </div>
            </aside>
        </uui-box>` : n``;
  }
  renderExport() {
    return n`<uui-box headline="Export">
            <p>Export all published mapped data to Relewise. Use this after changing mappings or to refresh existing data. Publication changes are exported automatically.</p>
            <p>Previously exported entities missing from published data are disabled when Umbraco manages their availability. Externally managed entities keep their enabled/disabled state.</p>
            <p>Configured Variants are refreshed with their parent Product. Products managed by Umbraco may also remove missing child Variants during either export.</p>
            <uui-button look="primary" label="Export all mapped entities" .state=${this.exportOperation === "full" ? "waiting" : void 0} ?disabled=${!this.canExport} @click=${() => this.exportEntities()}>Export all mapped entities</uui-button>
            ${this.exporting ? n`<p role="status">${this.exportOperation === "cleanup" ? "Export and cleanup requested." : "Full export requested."} This can take a while for larger sites. Keep this dashboard open until it finishes.</p>` : ""}
            <div role="status" aria-live="polite">${this.result ? n`<p class="success">${this.result}</p>` : ""}</div>
            ${this.exportError ? n`<p role="alert" class="error">${this.exportError}</p>` : ""}
            ${this.configuration?.mappings.some((e) => e.export) ? "" : n`<p>Configure an exported entity mapping to enable export.</p>`}
            <details><summary>Maintenance</summary>
                <p>Run a full export and permanently delete entities missing from the published data. Cleanup only applies to entities with source-node metadata and an eligible mapping listed below; it does not clear the Dataset.</p>
                ${this.cleanupMappings().length ? n`<p>Eligible document types: <code>${this.cleanupMappings().map((e) => e.documentTypeAlias).join(", ")}</code>.</p>` : n`<p>No exported mappings permit permanent deletion.</p>`}
                ${this.externallyManagedMappings().length ? n`<p>Retained under external control: <code>${this.externallyManagedMappings().map((e) => e.documentTypeAlias).join(", ")}</code>.</p>` : ""}
                <uui-button look="secondary" color="danger" label="Export and permanently delete missing entities" .state=${this.exportOperation === "cleanup" ? "waiting" : void 0} ?disabled=${!this.canExport || !this.cleanupMappings().length} @click=${() => this.confirmCleanup()}>Export and permanently delete missing entities</uui-button>
            </details>
        </uui-box>`;
  }
  renderConnectionTable(e, t, i = !0) {
    return n`<div class="table-scroll"><uui-table aria-label=${t}>
            <uui-table-head>
                ${i ? n`<uui-table-head-cell>Connection</uui-table-head-cell>` : ""}
                <uui-table-head-cell>Client</uui-table-head-cell>
                <uui-table-head-cell>Dataset ID</uui-table-head-cell>
                <uui-table-head-cell>Server</uui-table-head-cell>
                <uui-table-head-cell>Timeout (seconds)</uui-table-head-cell>
            </uui-table-head>
            ${e.map((a) => n`<uui-table-row>
                ${i ? n`<uui-table-cell>${a.configuration}</uui-table-cell>` : ""}
                <uui-table-cell>${a.name}</uui-table-cell>
                <uui-table-cell class="identifier">${a.options.datasetId}</uui-table-cell>
                <uui-table-cell>${a.options.serverUrl ?? "Relewise default server"}</uui-table-cell>
                <uui-table-cell>${a.options.timeout}</uui-table-cell>
            </uui-table-row>`)}
        </uui-table></div>`;
  }
  renderConnections(e) {
    const t = e.named.flatMap((r) => {
      const d = r.isDefault ? "Default connection" : r.name;
      return [
        { name: "Tracker", options: r.tracker },
        { name: "Searcher", options: r.searcher },
        { name: "Recommender", options: r.recommender },
        { name: "Data accessor", options: r.dataAccessor },
        { name: "Search administrator", options: r.searchAdministrator },
        { name: "Analyzer", options: r.analyzer }
      ].map((o) => ({ ...o, configuration: d, isDefault: r.isDefault }));
    }), i = t.filter((r) => r.isDefault), a = t.filter((r) => !r.isDefault);
    return n`<uui-box headline="Connection details">
            <p>These settings are configured through application settings and C# registration. Restart the site after changing them.</p>
            <h3>Default connection</h3>
            <p>Used when application code requests a Relewise client without specifying a name.</p>
            ${i.length ? this.renderConnectionTable(i, "Default connection", !1) : n`<p>No default connection is configured.</p>`}
            <h3>Named connections</h3>
            <p>Used when application code requests a Relewise client by its registered name. Each connection inherits default settings unless overridden.</p>
            ${a.length ? this.renderConnectionTable(a, "Named connections") : n`<p>No additional named connections are configured.</p>`}
            <details><summary>Connections used by the Umbraco integration</summary>
                <p>The integration tracker sends exports and publication updates.
                    The behavioral tracker sends page views, basket changes and purchases.
                    Each named client inherits the default connection independently.</p>
                ${J(e) ? n`<p>Configure <code>Relewise_UmbracoClientName</code> for exports and
                        <code>Relewise_UmbracoBehavioralTracking</code> for behavioral events.</p>` : n`<p role="alert">Behavioral tracking is unavailable. Configure a default SDK connection
                        or the named client <code>Relewise_UmbracoBehavioralTracking</code>.</p>`}
                ${this.renderConnectionTable(e.integrationClients.map((r) => ({
      ...r,
      name: r.name === "Tracker" ? "Integration tracker" : r.name,
      configuration: "Umbraco integration"
    })), "Umbraco integration connections", !1)}
            </details>
            <p><a href="https://github.com/Relewise/relewise-sdk-csharp-extensions#reading-configuration" target="_blank" rel="noopener noreferrer" aria-label="SDK configuration (opens in a new tab)">SDK configuration <span aria-hidden="true">↗</span></a> · <a href=${this.docs + "validation-and-troubleshooting.md"} target="_blank" rel="noopener noreferrer" aria-label="Troubleshooting (opens in a new tab)">Troubleshooting <span aria-hidden="true">↗</span></a></p>
        </uui-box>`;
  }
  helpLinks() {
    return n`<p><a href="https://github.com/Relewise/relewise-integrations-umbraco#readme" target="_blank" rel="noopener noreferrer">Integration documentation</a> · <a href=${this.docs + "entity-mapping.md"} target="_blank" rel="noopener noreferrer">Entity mapping and tracking</a></p>`;
  }
  render() {
    return n`<section id="relewise-dashboard" aria-label="Relewise dashboard">
            ${this.loading ? n`<uui-box headline="Relewise integration"><p role="status"><uui-loader></uui-loader> Loading configuration…</p></uui-box>` : ""}
            ${this.configurationError ? n`<uui-box headline=${this.configurationHeading}><p role="alert" class="error">${this.configurationError}</p><p>Settings are configured in code and application configuration.</p><uui-button look="secondary" label="Reload configuration" @click=${() => this.loadConfiguration()}>Reload configuration</uui-button>${this.helpLinks()}</uui-box>` : ""}
            ${this.configuration ? n`${this.renderOverview(this.configuration)}${this.renderMappings(this.configuration)}${this.renderSearch(this.configuration)}${this.renderExport()}${this.renderConnections(this.configuration)}` : ""}
        </section>`;
  }
};
w.styles = te`
        :host { display: block; }
        #relewise-dashboard { display: grid; gap: var(--uui-size-space-5); padding: var(--uui-size-layout-1); }
        p { line-height: 1.6; }
        .integration-overview { border-top: 3px solid #3764e4; }
        .integration-header { display: flex; align-items: center; justify-content: space-between; flex-wrap: wrap; gap: var(--uui-size-space-5); margin-bottom: var(--uui-size-space-5); }
        .relewise-logo { width: 194px; max-width: 100%; height: auto; }
        .integration-links { display: flex; align-items: center; flex-wrap: wrap; gap: var(--uui-size-space-5); }
        .intro { margin-top: 0; }
        .overview { display: grid; grid-template-columns: repeat(auto-fit, minmax(260px, 1fr)); gap: var(--uui-size-space-5); }
        dt { font-weight: 600; margin-bottom: var(--uui-size-space-2); }
        dd { margin: 0; overflow-wrap: anywhere; }
        small { color: var(--uui-color-text-alt); }
        .identifier { overflow-wrap: anywhere; }
        .table-scroll { overflow-x: auto; }
        uui-table { width: 100%; }
        uui-box { min-width: 0; }
        uui-table-cell { vertical-align: top; overflow-wrap: anywhere; }
        details { margin-top: var(--uui-size-space-5); border-top: 1px solid var(--uui-color-border); padding-top: var(--uui-size-space-4); }
        summary { cursor: pointer; font-weight: 600; }
        .configuration-table { width: 100%; border-collapse: separate; border-spacing: 0; border: 1px solid var(--uui-color-divider-standalone); border-radius: var(--uui-border-radius-3); }
        .configuration-table th, .configuration-table td { text-align: left; vertical-align: top; padding: var(--uui-size-space-5); border-bottom: 1px solid var(--uui-color-divider-standalone); }
        .configuration-table thead th { font-weight: 600; }
        .configuration-table tbody th { font-weight: normal; }
        .configuration-table tr[hidden] { display: none; }
        .configuration-table tr:last-child td { border-bottom: 0; }
        .configuration-details { padding: var(--uui-size-space-3); background: var(--uui-color-surface-alt); }
        .configuration-details-grid { display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: var(--uui-size-space-5); }
        .configuration-details-grid section:first-child { grid-column: 1 / -1; }
        .provider-details-grid { display: grid; grid-template-columns: repeat(auto-fit, minmax(250px, 1fr)); gap: var(--uui-size-space-5); margin: 0; }
        .provider-details-grid p:last-child { margin-bottom: 0; }
        .index-statistics-note { display: flex; align-items: flex-start; gap: var(--uui-size-space-4); padding: var(--uui-size-space-5); border-left: 3px solid #3764e4; background: var(--uui-color-surface-alt); }
        .index-statistics-note uui-icon { flex-shrink: 0; margin-top: 2px; color: var(--uui-color-interactive); }
        .index-statistics-note p { margin: 0 0 var(--uui-size-space-3); }
        .configuration-details h3 { margin-top: 0; }
        .detail-toggle { font: inherit; cursor: pointer; border: 1px solid var(--uui-color-border); border-radius: var(--uui-border-radius); padding: var(--uui-size-space-3) var(--uui-size-space-4); color: var(--uui-color-interactive); background: var(--uui-color-surface); white-space: nowrap; }
        .detail-toggle:hover { background: var(--uui-color-surface-alt); }
        .detail-toggle:focus-visible { outline: 2px solid var(--uui-color-focus); outline-offset: 2px; }
        .configuration-details li { margin-bottom: var(--uui-size-space-3); line-height: 1.6; }
        .visually-hidden { position: absolute; width: 1px; height: 1px; padding: 0; overflow: hidden; clip-path: inset(50%); white-space: nowrap; }
        @media (max-width: 900px) { .configuration-details-grid { grid-template-columns: minmax(0, 1fr); } }
        h3 { font-size: var(--uui-type-default-size); }
        code { overflow-wrap: anywhere; }
        .error { color: var(--uui-color-danger); }
        .success { color: var(--uui-color-positive); }
        a { color: var(--uui-color-interactive); }
    `;
E([
  k()
], w.prototype, "loading", 2);
E([
  k()
], w.prototype, "exportOperation", 2);
E([
  k()
], w.prototype, "configuration", 2);
E([
  k()
], w.prototype, "configurationError", 2);
E([
  k()
], w.prototype, "configurationHeading", 2);
E([
  k()
], w.prototype, "result", 2);
E([
  k()
], w.prototype, "exportError", 2);
E([
  k()
], w.prototype, "expandedMappings", 2);
E([
  k()
], w.prototype, "expandedProviders", 2);
w = E([
  ie("relewise-dashboard")
], w);
const Ae = (e) => {
  e.consumeContext(ee, (t) => {
    if (t) {
      var i = t.getOpenApiConfiguration();
      U.setConfig({
        baseUrl: i.base,
        auth: i.token,
        credentials: "include"
      });
    }
  });
}, Me = (e, t) => {
  console.log("Goodbye from Relewise 👋");
};
export {
  w as RelewiseDashboardElement,
  Ae as onInit,
  Me as onUnload
};
//# sourceMappingURL=entrypoint-D4v6fTaZ.js.map
