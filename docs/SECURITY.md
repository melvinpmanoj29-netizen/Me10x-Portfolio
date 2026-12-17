# Security

The ASP.NET Core API verifies password hashes and uses an HttpOnly cookie with a one-hour non-sliding lifetime. Production requires HTTPS, secure cookies and an allowed frontend origin. Keep the Data Protection key and persisted key ring secure across restarts. The server checks account enablement, role and session version. Logout increments the version. Keep login rate limiting and account lockout enabled.

Privileged writes require admin authorization and antiforgery tokens. The API exposes only published portfolio content. Treat media visibility independently from references. The contact API validates submissions, limits requests and verifies Turnstile outside the Development loopback challenge. Keep API credentials on the server. See [deployment](PRODUCTION_DEPLOYMENT.md).
