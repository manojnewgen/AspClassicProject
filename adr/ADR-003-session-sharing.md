# ADR 003: Shared Cookie vs Database Token for Session Sharing

## Status
Approved

## Context
When sharing session contexts between the bridge and Classic ASP, we must select an exchange mechanism that guarantees security, prevents replay/hijackings, and respects the boundaries of Classic ASP.

## Decision
We choose the **Database-Backed Single-Use Token Exchange** over Shared Cookies.

### Comparison

| Metric | Database Token Exchange | Shared Cookies |
| :--- | :--- | :--- |
| **Tamper Protection** | Immutable state stored in SQL Server. Token is just an unguessable GUID. | High risk. VBScript must decrypt the cookie locally to read contents. |
| **Replay Prevention** | Native. Deleted immediately on first use. Hitting same URL twice fails. | Weak. Requires checking timestamps or maintaining cookie blacklists in VBScript. |
| **Decrypt Requirement** | None. Simple database SELECT query. | High. Classic ASP must parse and decrypt cookie payloads using AES/RSA. |
| **VBScript Overhead** | Negligible. | Heavy. Classic ASP lacks native cryptographic libraries. |

### Rationale
Shared Cookies require the ASP.NET Core bridge to encrypt a cookie (e.g. using ASP.NET Data Protection) and Classic ASP to decrypt it. Since Classic ASP does not share the same data protection keys or algorithms easily without using COM interop, this introduces high coupling and complexity. The Database Token Exchange keeps the sensitive information in SQL Server, passing only a cryptographically random, short-lived (2 minutes), single-use identifier via the query string.
