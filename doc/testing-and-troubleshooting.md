# Testing and Troubleshooting Guide

This guide outlines verification plans for testing the Okta SAML 2.0 Integration PoC.

## IIS Configuration Guide for Classic ASP
To run Classic ASP locally in Windows IIS:
1. Open **Turn Windows features on or off**.
2. Expand **Internet Information Services** > **World Wide Web Services** > **Application Development Features** and check **ASP**.
3. Open IIS Manager. Right-click **Sites** > **Add Website**.
   - Site Name: `ClassicASPPortal`
   - Physical Path: `c:\Manoj\ASPClassicProject\classic-asp`
   - Port: `8080` (or host it under a subfolder of port 80/443)
4. Ensure the Application Pool has **Enable 32-Bit Applications** set to `True` if using 32-bit database drivers (if relevant), and ensure the identity has read/write permissions to the `ASPClassicProject` folder.

---

## Testing Procedures

### 1. Verification of the Token Exchange Flow (Zero Trust)
1. Launch the .NET Bridge on port `5098` (`dotnet run` in Web project).
2. Open a browser and navigate to the Classic ASP page: `http://localhost:8080/Login.asp` (assuming IIS is hosted on 8080).
3. Click **Sign In with Okta**. This redirects to the bridge, generating a `SAMLRequest` redirecting to Okta.
4. After logging in through Okta, the browser will receive a POST callback to the bridge ACS (`http://localhost:5098/Auth/Callback`).
5. The Bridge validates the SAML response, inserts a single-use token in SQL Server, and redirects to:
   `http://localhost:8080/LoginCallback.asp?token=<GUID-TOKEN>`
6. Classic ASP retrieves the token, matches it, creates `Session("UserId")`, deletes the token, and redirects to `Default.asp`.

### 2. Single-Use Verification (Replay Protection)
- **Test**: Capture the redirected URL `http://localhost:8080/LoginCallback.asp?token=<GUID>` and attempt to copy and paste it into a new tab or refresh the browser page.
- **Expected Outcome**: Classic ASP must display **Authentication Failed: The single-use token has expired or is invalid.** because the token is deleted from the `dbo.WebSessions` table immediately upon first access.

### 3. Expiration Verification
- **Test**: Pause the execution or delay the redirection to `LoginCallback.asp` for more than 2 minutes.
- **Expected Outcome**: Hitting the callback url after 2 minutes must display a token validation error, as the database entry expires automatically.

---

## Troubleshooting Error Codes

| Error Code | Potential Root Cause | Recommended Action |
| :--- | :--- | :--- |
| `INVALID_SIGNATURE` | The public signing certificate configured in the bridge `appsettings.json` does not match the key used by Okta to sign assertions. | Re-export the public certificate (.cert or .pem) from the Okta application console and copy it into the `SigningCertificate` field in `appsettings.json`. |
| `INRESPONSETO_MISMATCH` | The `InResponseTo` attribute in the SAML XML assertion does not match the `SAML_Request_ID` correlation cookie set in the user's browser. | Ensure cookies are enabled, and check that the domain hosting the bridge matches (SameSite cookie restrictions can block cookies in cross-site redirects). |
| `REPLAY_ATTACK_DETECTED` | The assertion ID has already been verified and recorded in `dbo.SAMLReplayCache`. | Clear browser cache/cookies and start login from `Login.asp` again. |
| `EXPIRED_ASSERTION` | System clock drift. | Ensure the server system clock is synchronized (NTP). Adjust the `ClockSkewSeconds` in `appsettings.json` if needed. |
