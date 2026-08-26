// Unifies every module app + the API under one local origin (http://localhost:8090), the same
// way Nginx will in production (his.greenland.com/emr, /billing, ... + /api). Cookie- and
// BroadcastChannel-based SSO only actually works same-origin, so this proxy is what makes the
// local E2E verification of the SSO loop faithful instead of a partial simulation.
// Port 8090 (not the conventional 8080) because 8080 is occupied on some dev machines by an
// unrelated local service (e.g. Oracle's TNS listener) -- keep this in sync with every app's
// environment.development.ts apiBaseUrl/shellUrl/moduleUrls and tools/sso-e2e.mjs.
import http from 'node:http';
import httpProxy from 'http-proxy';

const PROXY_PORT = 8090;

const routes = [
  // The API owns the /api namespace itself (its routes are literally `api/v{version}/...`), so
  // it is NOT stripped. The module apps below are NOT stripped either: each one's project.json
  // sets `baseHref` to its own mount prefix (e.g. his-hr -> "/hr/") for both its production AND
  // development build configurations, so its dev server only recognizes requests that still
  // carry that prefix -- stripping it here causes the Angular dev-server to reject every request
  // with a "configured with a public base URL of /x" error. Keeping the prefix also matches how
  // a real path-based Nginx reverse proxy behaves in production (it forwards the full path, it
  // doesn't rewrite it), which is the whole point of this proxy per the file-level comment above.
  { prefix: '/api', target: 'http://localhost:5185', stripPrefix: false }, // matches API launchSettings.json's "http" profile
  { prefix: '/emr', target: 'http://localhost:4201', stripPrefix: false },
  { prefix: '/billing', target: 'http://localhost:4202', stripPrefix: false },
  { prefix: '/pharmacy', target: 'http://localhost:4203', stripPrefix: false },
  { prefix: '/lab', target: 'http://localhost:4204', stripPrefix: false },
  { prefix: '/inventory', target: 'http://localhost:4205', stripPrefix: false },
  { prefix: '/hr', target: 'http://localhost:4606', stripPrefix: false }, // 4206 -> 4606: see note below
  { prefix: '/', target: 'http://localhost:4600', stripPrefix: false }, // his-shell -- must stay last (catch-all)
  // shell/hr moved off the 42xx ports some machines fall into a Windows dynamic port-exclusion
  // range (netsh int ipv4 show excludedportrange) -- serve both with an explicit --port matching
  // these targets if that happens (`net stop winnat && net start winnat` as admin also clears it).
];

const proxy = httpProxy.createProxyServer({ changeOrigin: true, autoRewrite: true });

proxy.on('error', (err, _req, res) => {
  console.error('[dev-proxy] upstream error:', err.message);
  res.writeHead(502, { 'Content-Type': 'text/plain' });
  res.end('Bad gateway (is the target dev server / API running?)');
});

const server = http.createServer((req, res) => {
  const route = routes.find((r) => req.url === r.prefix || req.url.startsWith(`${r.prefix}/`) || r.prefix === '/');

  if (route.stripPrefix) {
    const stripped = req.url.slice(route.prefix.length);
    req.url = stripped === '' || stripped.startsWith('?') ? `/${stripped}` : stripped;
  }

  proxy.web(req, res, { target: route.target });
});

server.listen(PROXY_PORT, () => {
  console.log(`[dev-proxy] listening on http://localhost:${PROXY_PORT}`);
  for (const route of routes) {
    console.log(`  ${route.prefix.padEnd(10)} -> ${route.target}`);
  }
});
