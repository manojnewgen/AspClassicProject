<%@ Language=VBScript %>
<% Option Explicit %>
<%
' If already authenticated, redirect to secure portal
If Session("UserId") <> "" Then
    Response.Redirect "Default.asp"
    Response.End
End If
%>
<!DOCTYPE html>
<html lang="en">
<head>
    <meta charset="utf-8">
    <meta name="viewport" content="width=device-width, initial-scale=1.0">
    <title>Sign In - Enterprise Portal</title>
    <style>
        :root {
            --bg-color: #f4f5f7;
            --card-bg: #ffffff;
            --text-primary: #172b4d;
            --text-secondary: #5e6c84;
            --primary-color: #0052cc; /* Professional Atlassian/Microsoft Corporate Blue */
            --primary-hover: #0065ff;
            --primary-active: #0747a6;
            --border-color: #dfe1e6;
            --focus-ring: 0 0 0 3px rgba(38, 132, 255, 0.6);
            --shadow-soft: 0 4px 12px rgba(9, 30, 66, 0.08), 0 0 1px rgba(9, 30, 66, 0.2);
            --font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif;
        }

        * {
            box-sizing: border-box;
        }

        body {
            font-family: var(--font-family);
            background-color: var(--bg-color);
            color: var(--text-primary);
            display: flex;
            justify-content: center;
            align-items: center;
            min-height: 100vh;
            margin: 0;
            padding: 20px;
        }

        .login-container {
            width: 100%;
            max-width: 440px;
        }

        .login-card {
            background-color: var(--card-bg);
            border: 1px solid var(--border-color);
            border-radius: 8px;
            box-shadow: var(--shadow-soft);
            padding: 40px;
            text-align: center;
        }

        .logo-placeholder {
            margin-bottom: 24px;
            display: flex;
            justify-content: center;
            align-items: center;
        }

        /* Modern Abstract Corporate Logo Mark */
        .logo-icon {
            width: 42px;
            height: 42px;
            background: linear-gradient(135deg, var(--primary-color) 0%, #00a3bf 100%);
            border-radius: 8px;
            display: flex;
            align-items: center;
            justify-content: center;
            box-shadow: 0 2px 4px rgba(0, 82, 204, 0.2);
        }

        .logo-icon::after {
            content: "";
            width: 18px;
            height: 18px;
            border: 3px solid #ffffff;
            border-radius: 3px;
            transform: rotate(45deg);
        }

        h1 {
            font-size: 24px;
            font-weight: 600;
            color: var(--text-primary);
            margin: 0 0 8px 0;
            letter-spacing: -0.01em;
        }

        .description {
            font-size: 14px;
            color: var(--text-secondary);
            line-height: 1.5;
            margin: 0 0 32px 0;
        }

        .btn-signin {
            display: flex;
            align-items: center;
            justify-content: center;
            width: 100%;
            background-color: var(--primary-color);
            color: #ffffff;
            border: none;
            border-radius: 4px;
            padding: 12px 24px;
            font-size: 15px;
            font-weight: 600;
            cursor: pointer;
            transition: background-color 0.15s ease-in-out, box-shadow 0.15s ease-in-out;
            outline: none;
        }

        .btn-signin:hover {
            background-color: var(--primary-hover);
        }

        .btn-signin:active {
            background-color: var(--primary-active);
        }

        .btn-signin:focus-visible {
            box-shadow: var(--focus-ring);
        }

        .btn-text {
            display: inline-block;
        }

        /* Loading Spinner */
        .spinner {
            display: none;
            width: 18px;
            height: 18px;
            border: 2px solid rgba(255, 255, 255, 0.35);
            border-radius: 50%;
            border-top-color: #ffffff;
            animation: spin 0.75s linear infinite;
            margin-left: 10px;
        }

        @keyframes spin {
            to { transform: rotate(360deg); }
        }

        /* Footer brand credits */
        .footer-brand {
            margin-top: 24px;
            text-align: center;
            font-size: 12px;
            color: var(--text-secondary);
        }

        /* Accessibility: high contrast outline fallback for screen readers */
        .sr-only {
            position: absolute;
            width: 1px;
            height: 1px;
            padding: 0;
            margin: -1px;
            overflow: hidden;
            clip: rect(0, 0, 0, 0);
            border: 0;
        }
    </style>
</head>
<body>
    <div class="login-container">
        <main class="login-card" role="main">
            <div class="logo-placeholder">
                <div class="logo-icon" aria-hidden="true"></div>
            </div>
            
            <h1>Sign In</h1>
            <p class="description">Sign in using your corporate Okta account to access the application.</p>
            
            <form id="loginForm" action="http://localhost:5098/Auth/Login" method="get" onsubmit="handleLoginSubmit(event)">
                <button type="submit" id="submitBtn" class="btn-signin" aria-live="polite">
                    <span class="btn-text">Sign in with Okta</span>
                    <span class="spinner" id="btnSpinner" aria-hidden="true"></span>
                </button>
            </form>
        </main>
        
        <footer class="footer-brand" role="contentinfo">
            &copy; <%= Year(Date) %> Enterprise Portal. All rights reserved.
        </footer>
    </div>

    <script>
        function handleLoginSubmit(event) {
            const btn = document.getElementById('submitBtn');
            const spinner = document.getElementById('btnSpinner');
            const textSpan = btn.querySelector('.btn-text');

            // Disable interaction to prevent double-submits
            btn.style.pointerEvents = 'none';
            btn.style.opacity = '0.75';

            // Show loading indicators
            textSpan.textContent = 'Redirecting to Okta...';
            spinner.style.display = 'inline-block';
        }
    </script>
</body>
</html>
