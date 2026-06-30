<%@ Language=VBScript %>
<% Option Explicit %>
<%
' If already authenticated, redirect to secure portal
If Session("UserId") <> "" Then
    Response.Redirect "Default.asp"
End If
%>
<!DOCTYPE html>
<html>
<head>
    <meta charset="utf-8">
    <title>Enterprise Portal - Log In</title>
    <style>
        body {
            font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif;
            background: linear-gradient(135deg, #0f172a 0%, #1e293b 100%);
            display: flex;
            justify-content: center;
            align-items: center;
            height: 100vh;
            margin: 0;
            color: #f8fafc;
        }
        .login-card {
            background: #1e293b;
            border: 1px solid #334155;
            padding: 40px;
            border-radius: 16px;
            box-shadow: 0 10px 25px -5px rgba(0, 0, 0, 0.3), 0 8px 10px -6px rgba(0, 0, 0, 0.3);
            max-width: 400px;
            width: 100%;
            text-align: center;
        }
        h2 {
            margin-top: 0;
            margin-bottom: 8px;
            color: #38bdf8;
            font-size: 24px;
            font-weight: 700;
        }
        p {
            font-size: 14px;
            color: #94a3b8;
            margin-bottom: 30px;
            line-height: 1.5;
        }
        .btn-okta {
            background-color: #0284c7;
            color: white;
            border: none;
            padding: 14px 28px;
            font-size: 16px;
            font-weight: 600;
            border-radius: 8px;
            cursor: pointer;
            width: 100%;
            transition: all 0.2s ease-in-out;
            box-shadow: 0 4px 6px -1px rgba(2, 132, 199, 0.4);
        }
        .btn-okta:hover {
            background-color: #0369a1;
            box-shadow: 0 4px 12px rgba(2, 132, 199, 0.6);
            transform: translateY(-1px);
        }
        .btn-okta:active {
            transform: translateY(0);
        }
    </style>
</head>
<body>
    <div class="login-card">
        <h2>Enterprise SSO Gateway</h2>
        <p>Access the Classic ASP legacy application securely using Okta SAML 2.0 Federated Authentication.</p>
        <form action="http://localhost:5098/Auth/Login" method="get">
            <button type="submit" class="btn-okta">Sign In with Okta</button>
        </form>
    </div>
</body>
</html>
