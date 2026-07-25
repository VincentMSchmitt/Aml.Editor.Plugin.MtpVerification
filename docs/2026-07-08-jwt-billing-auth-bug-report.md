# JWT Billing Auth 401 — Investigation Report

**Date:** 2026-07-08
**Component:** `Aml.Editor.Plugin.MtpVerification` — sign-in flow (`SemodiaAuthClient`, `MtpVerificationView`)
**Status:** Root cause isolated to the live Semodia API gateway. No further client-side fix available.

## Symptom

Signing in via the sandbox plugin's Settings dialog fails after a successful login:

```
Sign-in failed: Plan lookup failed: unauthorized. Server said: JWT is missing or invalid | JWT payload: {...}
```

The JWT payload attached to the error decodes to a well-formed, currently-valid token (`nbf`/`exp` bracket the current time), so the failure looked like a client bug, not an expired/malformed token.

## Tests performed

1. **Reproduced in the sandbox** (`AmlEditorPlugInSandbox`, plugin pointed at `https://api.mtp.semodia.com/v2/`). Login succeeded and returned a real JWT; the subsequent plan-name lookup (`billing/plan/name`) returned `401` with body `JWT is missing or invalid`.

2. **Checked in-repo migration docs** (`docs/superpowers/plans/2026-07-07-jwt-login-workflow-migration.md`, dated the day before this investigation). It specifies the WPF shell's `HttpClient.BaseAddress` should have been updated to `https://api.platform.semodia.com/v1/` as part of the JWT migration (commit `8ebf067`), but `MtpVerificationView.xaml.cs:15` still had the pre-migration `https://api.mtp.semodia.com/v2/`. Applied that fix.

3. **Rebuilt and retested** — new failure: `Der angegebene Host ist unbekannt. (api.platform.semodia.com:443)`. DNS lookup confirmed `api.platform.semodia.com` is **NXDOMAIN** — this host was never actually provisioned. The migration plan's stated hostname was aspirational/incorrect.

4. **DNS research**: only `api.mtp.semodia.com` resolves (CNAME → `platform02.ext.semodia.com`). Fetched the live OpenAPI spec directly from the server (`GET https://api.mtp.semodia.com/swagger/v1/swagger.json`, title "Semodia Platform API", version `v1`). It only documents `/v1/...` routes (`/v1/userManagement/user/token`, `/v1/billing/plan/name`, `/v1/MtpValidator/validate`, etc.) — no `/v2/` routes exist in the spec.

5. **Applied corrected fix**: `BaseAddress = new Uri("https://api.mtp.semodia.com/v1/")`. Rebuilt, retested in the sandbox with real credentials — **same failure**, byte-for-byte identical error, just a different `jti`/timestamps in the fresh token.

6. **Manual curl reproduction**, bypassing the C# client entirely, using a real JWT obtained directly from `GET /v1/userManagement/user/token`:
   ```
   curl -v "https://api.mtp.semodia.com/v1/billing/plan/name" -H "Authorization: Bearer <real JWT>"
   → HTTP/1.1 401 Unauthorized
   → JWT is missing or invalid
   ```
   No `WWW-Authenticate` header on the response — this is a custom auth-failure message, not the ASP.NET Core `JwtBearer` default challenge text. Confirmed `/v1/` and `/v2/` paths on this host return **identical** status codes for both the login and billing routes, meaning the version segment isn't meaningfully routed/validated by the gateway.

7. **Broadened the test across every protected route** on the gateway, using the same valid, non-expired JWT:

   | Endpoint | With valid Bearer JWT | No auth at all |
   |---|---|---|
   | `v1/Mtp/project` | 401 | 401 |
   | `v1/Repositories` | 401 | 401 |
   | `v1/Pea/type` | 401 | 401 |
   | `v1/billing/plan/name` | 401 | 401 |
   | `v1/s88` | 401 | 401 |
   | `v1/Ping` (public) | 200 | 200 |

   A valid signed token and no token at all produce **identical results on every protected route**. `Ping`, the one public/unauthenticated route, works regardless.

## Root cause

JWT Bearer authentication is not functioning anywhere on the `api.mtp.semodia.com` gateway. The login endpoint issues a correctly-signed, well-formed JWT matching its own documented schema, but no protected route actually validates/accepts the `Authorization: Bearer` header — it's treated the same as if it were absent. This is a server-side issue, not a client bug: verified independent of the C# client via raw `curl` against the live, swagger-documented API surface.

Given the migration plan/spec docs in this repo are dated the day before this investigation, the most likely explanation is that the JWT-based auth workflow was just designed and the client was migrated ahead of the backend actually enabling JWT Bearer validation (the gateway may still only be wired for the legacy `x-api-key` scheme).

## Current state of the code

`MtpVerificationView.xaml.cs:15` now points at `https://api.mtp.semodia.com/v1/` — the real, live, swagger-confirmed host and API version. This is correct and should stay, even though it didn't resolve today's symptom; reverting to `/v2/` would just point at a wrong/undocumented path for no benefit.

## Recommendation

Escalate to whoever owns the Semodia backend deployment with the reproduction in test 7 above. Nothing further can be fixed from the plugin side until JWT Bearer validation is enabled on the gateway.
