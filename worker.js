// The only server code of the website: the game's anonymous "opened" count, passed on to Google Analytics.
// The API secret lives here (wrangler secret GA_API_SECRET), never in the game or the repo. Everything else is static (site/).
const MEASUREMENT_ID = "G-V5BLKD6G8L";

export default {
  async fetch(request, env) {
    if (request.method !== "POST" || new URL(request.url).pathname !== "/stats") return new Response("Not found", { status: 404 });
    const raw = await request.text();
    let ping;
    try { ping = raw.length <= 500 && JSON.parse(raw); } catch {}
    const ok = v => typeof v === "string" && /^[\w .-]{1,64}$/.test(v);
    if (!ping || !ok(ping.id) || !ok(ping.version) || !ok(ping.platform)) return new Response("Bad request", { status: 400 });
    await fetch(`https://www.google-analytics.com/mp/collect?measurement_id=${MEASUREMENT_ID}&api_secret=${env.GA_API_SECRET}`, {
      method: "POST",
      body: JSON.stringify({
        client_id: ping.id,
        events: [{ name: "game_start", params: { app_version: ping.version, os: ping.platform, session_id: String(Math.floor(Date.now() / 1000)), engagement_time_msec: 1 } }],
      }),
    });
    return new Response(null, { status: 204 });
  },
};
