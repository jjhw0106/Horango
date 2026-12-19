// Horango Dev Board — 웹 판 서버 (Cloudflare Pages Functions, 무료 요금제).
// 이 PC의 server.py 와 같은 주소를 흉내 낸다: 보드(메모·Todo·패치노트)는 D1 에 한 줄로, 나머지(모델 목록·수치·썸네일 색인)는
// 올릴 때 찍어 둔 정적 사본(/_data/*.json). 암호(BOARD_PASS)로 들어오고, 이 PC의 동기화는 SYNC_TOKEN 으로 부른다.
// 썸네일·원화·모델 파일(/thumbs /art /vendor /mv/file /_file)은 _routes.json 에서 빼 두어 이 함수를 거치지 않는다(공개 저장소에 있는 그림).

const enc = new TextEncoder();
const json = (o, status = 200, headers = {}) => new Response(JSON.stringify(o), {
  status, headers: { "content-type": "application/json; charset=utf-8", "cache-control": "no-store", ...headers },
});

async function hmac(key, msg) {
  const k = await crypto.subtle.importKey("raw", enc.encode(key), { name: "HMAC", hash: "SHA-256" }, false, ["sign"]);
  const sig = await crypto.subtle.sign("HMAC", k, enc.encode(msg));
  return [...new Uint8Array(sig)].map((b) => b.toString(16).padStart(2, "0")).join("");
}

function same(a, b) {
  if (typeof a !== "string" || typeof b !== "string" || a.length !== b.length) return false;
  let r = 0;
  for (let i = 0; i < a.length; i++) r |= a.charCodeAt(i) ^ b.charCodeAt(i);
  return r === 0;
}

function cookie(request, name) {
  for (const part of (request.headers.get("cookie") || "").split(";")) {
    const i = part.indexOf("=");
    if (i > 0 && part.slice(0, i).trim() === name) return part.slice(i + 1).trim();
  }
  return "";
}

const LOGIN = (msg) => `<!doctype html><html lang="ko"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Horango Dev Board</title>
<style>body{margin:0;min-height:100vh;display:grid;place-items:center;background:#1d1a17;color:#eee;font:16px system-ui,"Malgun Gothic",sans-serif}
form{width:min(88vw,340px);padding:28px;border-radius:14px;background:#2a2622;box-shadow:0 8px 30px #0008}
h1{margin:0 0 4px;font-size:22px;color:#f0b44c}p{margin:0 0 18px;color:#aaa;font-size:14px}
input,button{width:100%;box-sizing:border-box;padding:13px;border-radius:9px;border:1px solid #554c42;font-size:16px}
input{background:#1d1a17;color:#fff;margin-bottom:12px}button{background:#c8862a;color:#fff;border:0;font-weight:600}
.e{color:#ff8a7a;margin:0 0 12px;font-size:14px}</style>
<form method="post" action="/login"><h1>Horango Dev Board</h1><p>암호를 넣으면 이 기기에서는 다시 묻지 않아요.</p>
${msg ? `<div class="e">${msg}</div>` : ""}<input type="password" name="pass" placeholder="암호" autofocus autocomplete="current-password">
<button>들어가기</button></form></html>`;

const html = (body, status = 200) => new Response(body, { status, headers: { "content-type": "text/html; charset=utf-8", "cache-control": "no-store" } });

async function asset(env, request, path, type) {
  const r = await env.ASSETS.fetch(new Request(new URL(path, request.url).toString(), { method: "GET" }));
  if (r.status !== 200) return json({ ok: false, error: "없어요" }, 404);
  const h = new Headers(r.headers);
  if (type) h.set("content-type", type);
  h.set("cache-control", "no-store");
  return new Response(r.body, { status: 200, headers: h });
}

async function row(env) {
  return await env.DB.prepare("SELECT rev, updated_by, body FROM board WHERE id = 1").first();
}

export async function onRequest({ request, env }) {
  const url = new URL(request.url);
  const p = url.pathname;
  const method = request.method;

  // ---- 들어오기 ----
  if (p === "/login" && method === "POST") {
    const form = await request.formData().catch(() => null);
    const pass = form ? String(form.get("pass") || "") : "";
    if (!env.BOARD_PASS || !same(await hmac(env.COOKIE_KEY, pass), await hmac(env.COOKIE_KEY, env.BOARD_PASS))) {
      await new Promise((r) => setTimeout(r, 900)); // 마구 넣어 보기를 느리게
      return html(LOGIN("암호가 달라요."), 401);
    }
    const v = await hmac(env.COOKIE_KEY, "board-v1");
    return new Response(null, { status: 303, headers: { location: "/", "set-cookie": `hb=${v}; Path=/; Max-Age=31536000; HttpOnly; Secure; SameSite=Lax` } });
  }
  if (p === "/logout") {
    return new Response(null, { status: 303, headers: { location: "/", "set-cookie": "hb=; Path=/; Max-Age=0; HttpOnly; Secure; SameSite=Lax" } });
  }
  const bearer = (request.headers.get("authorization") || "").replace(/^Bearer\s+/i, "");
  const isSync = !!env.SYNC_TOKEN && same(await hmac(env.COOKIE_KEY, bearer), await hmac(env.COOKIE_KEY, env.SYNC_TOKEN));
  const isUser = same(cookie(request, "hb"), await hmac(env.COOKIE_KEY, "board-v1"));
  if (!isSync && !isUser) {
    if (p.startsWith("/api/") || p.startsWith("/_data/")) return json({ ok: false, error: "login" }, 401);
    return html(LOGIN(""), 401);
  }
  // 다른 사이트가 이 주소로 저장을 보내는 것 막기
  if (method !== "GET" && method !== "HEAD" && !isSync) {
    const origin = request.headers.get("origin");
    if (origin && origin !== url.origin) return json({ ok: false, error: "origin" }, 403);
  }

  // ---- 보드 ----
  if (p === "/api/ping") {
    return json({ app: "horango-asset-board", ok: true, remote: true, supports_releases: true, supports_data: false });
  }
  if (p === "/api/state") {
    const r = await row(env);
    const s = await env.ASSETS.fetch(new URL("/_data/state.json", request.url).toString()).then((x) => (x.ok ? x.json() : {})).catch(() => ({}));
    return json({ ...s, ok: true, rev: r ? r.rev : 0, updated_by: r ? r.updated_by : "" });
  }
  if (p === "/api/board" && method === "GET") {
    const r = await row(env);
    if (!r) return json({ ok: true, board: { schema: 1, rev: 0, assets: {}, custom: [], wishes: [], releases: [], known_ids: [], seq: { u: 0, w: 0, r: 0 } } });
    const b = JSON.parse(r.body);
    b.rev = r.rev; b.updated_by = r.updated_by;
    return json({ ok: true, board: b });
  }
  if (p === "/api/board" && method === "PUT") {
    const text = await request.text();
    if (text.length > 1500000) return json({ ok: false, error: "크기" }, 400);
    let req;
    try { req = JSON.parse(text); } catch (e) { return json({ ok: false, error: "json" }, 400); }
    if (!req || typeof req.board !== "object" || req.board === null || req.base_rev === undefined) return json({ ok: false, error: "base_rev 와 board 가 필요해요" }, 400);
    const base = parseInt(req.base_rev, 10) || 0;
    const who = isSync ? String(req.writer || "sync").slice(0, 20) : "web";
    const b = req.board;
    b.rev = base + 1; b.updated = new Date().toISOString().replace(/\.\d+Z$/, "Z"); b.updated_by = who;
    const body = JSON.stringify(b);
    // 한 문장으로 "판 번호가 그대로일 때만" 바꾼다 — 두 곳에서 동시에 저장해도 하나만 통과
    let res = await env.DB.prepare("UPDATE board SET rev = rev + 1, updated_by = ?1, body = ?2 WHERE id = 1 AND rev = ?3").bind(who, body, base).run();
    if (!res.meta.changes && base === 0) {
      res = await env.DB.prepare("INSERT OR IGNORE INTO board (id, rev, updated_by, body) VALUES (1, 1, ?1, ?2)").bind(who, body).run();
    }
    if (!res.meta.changes) {
      const r = await row(env);
      const cur = r ? JSON.parse(r.body) : {};
      if (r) { cur.rev = r.rev; cur.updated_by = r.updated_by; }
      return json({ ok: false, error: "conflict", rev: r ? r.rev : 0, board: cur }, 409);
    }
    return json({ ok: true, rev: b.rev, board: b });
  }

  // ---- 올릴 때 찍어 둔 사본 (읽기만) ----
  if (method !== "GET" && method !== "HEAD") {
    return json({ ok: false, error: "웹에서는 저장할 수 없는 항목이에요 — 이 PC의 보드에서 고쳐 주세요" }, 403);
  }
  if (p === "/api/catalog") return asset(env, request, "/_data/catalog.json", "application/json; charset=utf-8");
  if (p === "/api/thumbs") return asset(env, request, "/_data/thumbs.json", "application/json; charset=utf-8");
  if (p === "/api/concepts") return asset(env, request, "/_data/concepts.json", "application/json; charset=utf-8");
  if (p === "/api/gamedata") return asset(env, request, "/_data/gamedata.json", "application/json; charset=utf-8");
  if (p === "/api/mv/sources") return asset(env, request, "/_data/mv_sources.json", "application/json; charset=utf-8");
  if (p === "/api/mv/info") {
    return asset(env, request, url.searchParams.get("sig") === "1" ? "/_data/mv_sig.json" : "/_data/mv_info.json", "application/json; charset=utf-8");
  }
  if (p === "/api/file") {
    const q = (url.searchParams.get("p") || "").replace(/\\/g, "/").replace(/^\/+/, "");
    if (!q || q.includes("..")) return json({ ok: false }, 404);
    return asset(env, request, "/_file/" + q.split("/").map(encodeURIComponent).join("/"), null);
  }
  if (p.startsWith("/api/")) return json({ ok: false, error: "없는 주소" }, 404);
  return env.ASSETS.fetch(request);
}
