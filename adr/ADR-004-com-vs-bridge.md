# ADR 004: COM Components vs .NET Authentication Bridge

## Status
Approved

## Context
Classic ASP applications can call compiled DLLs using COM (Component Object Model) Interop (e.g. `Server.CreateObject("MyCustomValidator.Saml")`). We must decide whether to compile our SAML processing as a COM object or host it as an independent HTTP Authentication Bridge.

## Decision
We choose the **HTTP Authentication Bridge (.NET Web API)** over a COM component.

### Comparison

| Metric | HTTP Authentication Bridge | COM Component Interop |
| :--- | :--- | :--- |
| **IIS Configuration** | Standard IIS reverse proxy or simple redirects. | High friction. Requires registering DLLs via `regasm` and managing permissions. |
| **Upgrade/Maintenance** | Independent deployment. Modifying code only requires rebuilding the Web API. | Re-registering COM dlls often locks the IIS worker process (`w3wp.exe`), requiring IIS resets. |
| **Application Isolation** | High. Bridge errors don't crash the Classic ASP process. | Low. Unhandled errors in the COM component can crash the IIS worker process. |
| **Architecture** | Service-oriented, standard HTTP protocol. | Heavily coupled to Windows registry and IIS runtime behaviors. |

### Rationale
COM components require administrator privileges on the server to register DLLs, and debugging them inside IIS can be incredibly challenging. Updating a COM DLL requires stopping the IIS application pool to unlock the file. An HTTP-based Authentication Bridge is completely isolated, easier to run, test, and deploy, and can be developed independently using modern CI/CD pipelines without interrupting the Classic ASP application.
