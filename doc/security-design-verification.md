# Security Design Verification Report

This document reviews the security implementations and defensive measures built into the Okta SAML 2.0 Integration PoC.

---

## 1. SAML Validation Core (Authentication Bridge)
To mitigate common SAML vulnerabilities, the C# Bridge implements strict checks on incoming XML assertions:

### A. XML Digital Signature Validation
- **Defense**: Uses `System.Security.Cryptography.Xml` to canonicalize the XML and verify the signature using Okta’s public X.509 signing certificate.
- **Risk Mitigation**: Prevents XML signature wrapping attacks and payload tampering.
- **Verification**: Evaluated with signature check unit tests.

### B. Timing Window Assertions
- **Defense**: Extracts `NotBefore` and `NotOnOrAfter` XML attributes from the `<saml:Conditions>` element. The bridge validates that:
  - `UtcNow + ClockSkew >= NotBefore`
  - `UtcNow - ClockSkew < NotOnOrAfter`
  - Tolerates a configurable clock skew (default 5 minutes / 300 seconds).
- **Risk Mitigation**: Blocks expired assertions or forward-dated assertions.

### C. Issuer & Audience Verification
- **Defense**: Compares the assertion’s `<saml:Issuer>` text against the configured Okta Entity ID, and `<saml:Audience>` against our Service Provider Metadata URL.
- **Risk Mitigation**: Ensures the assertion was explicitly intended for our application and issued by our trusted Okta tenant.

### D. InResponseTo Validation (CSRF Protection)
- **Defense**: The bridge generates a cryptographically random Request ID for the SAML `AuthnRequest` and stores it in a secure, transient browser cookie (`SAML_Request_ID`). The ACS callback checks that the SAML Response's `InResponseTo` attribute matches this cookie value.
- **Risk Mitigation**: Prevents unsolicited SAML assertions, session injection, and Cross-Site Request Forgery (CSRF).

---

## 2. Replay Attack Protection
SAML assertions are single-use tokens. If an attacker intercepts a SAML Response, they must be prevented from re-sending it.
- **Defense**: The bridge extracts the unique Assertion `ID` and inserts it into the SQL Server database table `dbo.SAMLReplayCache` with the assertion's expiration timestamp.
- **Implementation**: The database enforces a `PRIMARY KEY` constraint on `AssertionId`. If the same assertion ID is posted a second time, the database throws a duplicate key violation, and the bridge immediately rejects the request as a replay attack.
- **Automatic Cleanup**: A background cleanup script or scheduled task should clean up expired assertion records where `ExpiresAt < GETDATE()`.

---

## 3. Session Sharing Strategy (Secure Single-Use Token Exchange)
Since VBScript lacks the capability to securely parse or verify cryptographic signatures directly, we share the authenticated user context securely via database token exchanges:

- **Step 1 (Generate)**: After validating the assertion, the Bridge generates a cryptographically secure, random 36-character GUID token.
- **Step 2 (Store)**: The token is registered in the `dbo.WebSessions` table along with the user's mapped email, client IP address, user-agent, and a strict **2-minute expiration**.
- **Step 3 (Deliver)**: The browser is redirected back to Classic ASP:
  `http://localhost:8080/LoginCallback.asp?token=<Token>`
- **Step 4 (Consume & Delete)**: Classic ASP begins a SQL Server **Transaction**, queries the database to verify the token is valid, and **immediately deletes the token** (`DELETE FROM dbo.WebSessions WHERE Token = ?`) before committing the transaction and initializing `Session("UserId")`.
- **Security Guarantee**:
  - The token is only usable once. Even if a user refreshes their callback page, the token is gone.
  - The token is only valid for 2 minutes, minimizing the exposure window.
  - The sensitive claims remain in the database; only a random GUID is exposed in the browser's URL query string.

---

## 4. Secure Cookie Policies
Cookies set by the bridge (`SAML_Request_ID`) enforce secure defaults:
- `HttpOnly = true`: Restricts access from JavaScript (mitigates Cross-Site Scripting / XSS cookie stealing).
- `Secure = true`: Requires HTTPS transmission.
- `SameSite = SameSiteMode.None`: Necessary for cross-site POST responses from Okta, ensuring the browser sends the correlation cookie during callbacks.
