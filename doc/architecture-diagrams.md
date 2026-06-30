# Architecture Diagrams

This document contains visual diagrams for the system components and deployment layout.

## Component Diagram
The logical boundaries showing the loose coupling between Classic ASP and the .NET Bridge:

```mermaid
graph TD
    User([End User Browser])
    
    subgraph Classic ASP Application [IIS Web Server]
        Login[Login.asp]
        Callback[LoginCallback.asp]
        Home[Default.asp]
        SessionCheck[check_session.asp]
        SessionState[(VBScript Session State)]
    end
    
    subgraph .NET SAML Bridge [Kestrel / IIS Host]
        AuthCtrl[AuthController]
        SamlVal[SamlValidator]
        SigVer[XmlSignatureVerifier]
        SessSvc[DefaultSessionService]
        UserLookup[DefaultUserLookupService]
    end
    
    subgraph Database Layer [SQL Server]
        DB[(PortalDB)]
    end
    
    subgraph Okta IdP [Cloud Service]
        Okta[Okta Identity Provider]
    end

    User -->|Access| Login
    Login -->|Redirect| AuthCtrl
    AuthCtrl -->|SAMLRequest| Okta
    Okta -->|POST SAMLResponse| AuthCtrl
    AuthCtrl -->|Verify Signature| SigVer
    AuthCtrl -->|Enforce Conditions| SamlVal
    AuthCtrl -->|Resolve Local User| UserLookup
    AuthCtrl -->|Register Token| SessSvc
    SessSvc -->|Insert Token| DB
    AuthCtrl -->|Redirect with Token| Callback
    Callback -->|Validate & Delete Token| DB
    Callback -->|Initialize| SessionState
    Home -->|Validate Session| SessionCheck
    Home -->|Query User Details| DB
```

---

## Deployment Diagram
Physical hosting topology of the PoC system:

```mermaid
graph LR
    Browser([Web Browser])
    
    subgraph IIS Enterprise Server
        Port80[IIS Website: Port 8080 - Classic ASP Application]
        Port5098[IIS Kestrel Proxy: Port 5098 - .NET SAML Bridge]
    end
    
    subgraph DB Server
        SQL[(SQL Server LocalDB / MSSQL)]
    end
    
    subgraph Okta Cloud
        OktaSAML[Okta Federated IdP]
    end
    
    Browser -->|HTTPS| Port80
    Browser -->|HTTPS| Port5098
    Port5098 -->|SAML Protocol| OktaSAML
    Port5098 -->|ADO.NET Connection| SQL
    Port80 -->|OLE DB / ADODB Connection| SQL
```
