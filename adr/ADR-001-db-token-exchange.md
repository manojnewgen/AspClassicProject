# ADR 001: Database Token Exchange vs JWT for Session Sharing

## Status
Approved

## Context
We need a way for the .NET SAML Bridge to securely share the authenticated user session with the Classic ASP application. After validating the SAML Assertion, the bridge needs to tell Classic ASP which user logged in.

## Decision
We choose the **Database-Backed Secure Single-Use Token Exchange** over JSON Web Tokens (JWT).

### Comparison

| Metric | Database Token Exchange | JSON Web Tokens (JWT) |
| :--- | :--- | :--- |
| **Security (Replay)** | Native. Once verified, the token is deleted from the DB. Hitting the same URL again rejects it. | High complexity. Requires VBScript to track and black-list previously processed JWTs. |
| **Cryptographic Parsing** | None in VBScript. It queries the DB with a string token. | Heavy VBScript load. Classic ASP lacks native libraries to decrypt or verify HMAC-SHA256 signatures. |
| **Session Control** | Instant revocation. Delete token from DB. | Cryptographically signed but hard to revoke before expiry without maintaining a blacklist. |
| **Implementation Complexity** | Very Low. A standard SQL select/delete transaction in VBScript. | Extremely High. Requires custom VBScript code or a COM wrapper to decrypt and parse JWTs. |

### Rationale
Classic ASP lacks native cryptographic libraries to parse and verify JWT signatures securely. Implementing a signature checker in VBScript is highly error-prone. The Database Token Exchange relies on simple SQL transactions that Classic ASP handles easily and securely. By deleting the token immediately upon read in a SQL transaction (Zero Trust), we guarantee it is single-use, preventing replay attacks.
