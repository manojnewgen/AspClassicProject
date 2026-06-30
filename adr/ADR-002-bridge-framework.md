# ADR 002: ASP.NET Core (.NET 10.0) vs ASP.NET Framework (.NET 4.8) for the SAML Bridge

## Status
Approved

## Context
SAML processing requires a modern, secure cryptographic pipeline. We need to decide whether to write the Authentication Bridge using legacy ASP.NET Framework (.NET 4.8) or modern ASP.NET Core (.NET 10.0).

## Decision
We choose **ASP.NET Core (.NET 10.0)** for the Authentication Bridge.

### Comparison

| Metric | ASP.NET Core (.NET 10.0) | ASP.NET Framework (.NET 4.8) |
| :--- | :--- | :--- |
| **Security Defaults** | Modern cryptographic algorithms, HSTS, secure cookie defaults. | Legacy defaults. Susceptible to older SSL protocol handshakes and security vulnerabilities. |
| **Performance** | Exceptionally high request throughput. | Legacy pipeline overhead. |
| **Future Proofing** | Actively supported, cross-platform, modular. | Legacy/Maintenance-only mode. |
| **Dependency Injection** | Out-of-the-box built-in container. | Requires third-party containers (Autofac/Ninject). |
| **IIS Hosting** | Hostable via Kestrel behind IIS, or as a standalone app. | Native IIS dependency. |

### Rationale
ASP.NET Core (.NET 10.0) is cross-platform, modular, and built on modern security practices. It includes native support for DI, configuration management, and robust, high-performance HTTP operations. Legacy .NET 4.8 is in maintenance mode and lacks native support for modern features, making ASP.NET Core the superior long-term choice for security and maintainability.
