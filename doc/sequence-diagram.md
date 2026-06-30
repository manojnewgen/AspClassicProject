# Okta SAML 2.0 Integration Sequence Diagram

Below is the authentication sequence flow representing the single-use token exchange:

```mermaid
sequenceClient -> User -> Browser -> Classic ASP (Login.asp) -> SSO Gateway:
    Note over User, Classic ASP: User visits Login.asp
    Classic ASP->>Browser: Redirect to Bridge (http://localhost:5098/Auth/Login)
    Browser->>Bridge (AuthController): HTTP GET /Auth/Login
    Bridge->>Bridge: Generate AuthnRequest XML & Correlation ID
    Bridge->>Browser: Set SAML_Request_ID cookie & Redirect to Okta
    Browser->>Okta IdP: SAML AuthnRequest redirect
    Note over Okta IdP: Authenticate user & check MFA
    Okta IdP->>Browser: Return POST Form with SAMLResponse
    Browser->>Bridge (AuthController): HTTP POST /Auth/Callback (SAMLResponse)
    Bridge->>Bridge: Retrieve Cookie, validate signature & timing assertions
    Bridge->>Bridge: Query & update SAMLReplayCache
    Bridge->>Bridge: Map NameID/Claims & lookup/provision local user in DB
    Bridge->>Database (PortalDB): INSERT INTO WebSessions (Token, Email, ExpiresAt)
    Database-->>Bridge: Token Saved (2-min expiry)
    Bridge->>Browser: Delete Cookie & Redirect to /LoginCallback.asp?token=<token>
    Browser->>Classic ASP (LoginCallback.asp): GET /LoginCallback.asp?token=<token>
    Note over Classic ASP (LoginCallback.asp): Begin SQL Transaction
    Classic ASP->>Database (PortalDB): SELECT Email FROM WebSessions WHERE Token = ? & Active
    Database-->>Classic ASP: Mapped Email Returned
    Classic ASP->>Database (PortalDB): DELETE FROM WebSessions WHERE Token = ?
    Note over Classic ASP (LoginCallback.asp): Commit SQL Transaction
    Classic ASP->>Database (PortalDB): Resolve local user UserId & active status
    Database-->>Classic ASP: UserId returned
    Classic ASP->>Classic ASP: Set VBScript Session("UserId") = UserId
    Classic ASP->>Browser: Redirect to Default.asp
    Browser->>Classic ASP (Default.asp): GET /Default.asp (Session Validated)
    Classic ASP-->>Browser: Render authenticated homepage
```
