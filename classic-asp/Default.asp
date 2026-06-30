<%@ Language=VBScript %>
<% Option Explicit %>
<!--#include file="check_session.asp"-->
<!--#include file="db_connect.asp"-->
<%
Dim conn, rs, cmd, userId, username, email, firstName, lastName, fullName

userId = Session("UserId")

Set conn = GetConnection()
Set cmd = Server.CreateObject("ADODB.Command")
Set cmd.ActiveConnection = conn
cmd.CommandText = "SELECT Username, Email, FirstName, LastName FROM dbo.Users WHERE UserId = ?"
cmd.Parameters.Append cmd.CreateParameter("@UserId", 3, 1, , userId) ' 3 = adInteger

Set rs = cmd.Execute()
If Not rs.EOF Then
    username = rs("Username")
    email = rs("Email")
    firstName = rs("FirstName")
    lastName = rs("LastName")
    fullName = firstName & " " & lastName
    If Trim(fullName) = "" Then fullName = username
Else
    ' Session refers to non-existent user
    Session.Abandon()
    Response.Redirect "Login.asp"
    Response.End
End If

Set rs = Nothing
Set cmd = Nothing
conn.Close
Set conn = Nothing
%>
<!DOCTYPE html>
<html>
<head>
    <meta charset="utf-8">
    <title>Enterprise Portal - Home</title>
    <style>
        body {
            font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, "Helvetica Neue", Arial, sans-serif;
            background-color: #0f172a;
            color: #f8fafc;
            margin: 0;
            padding: 40px;
        }
        .container {
            max-width: 800px;
            margin: auto;
            background: #1e293b;
            border: 1px solid #334155;
            padding: 40px;
            border-radius: 16px;
            box-shadow: 0 10px 25px -5px rgba(0, 0, 0, 0.3);
        }
        h1 {
            color: #38bdf8;
            margin-top: 0;
        }
        .user-info {
            background-color: #334155;
            padding: 20px;
            border-radius: 8px;
            margin: 20px 0;
        }
        .user-info p {
            margin: 8px 0;
            font-size: 16px;
        }
        .user-info strong {
            color: #38bdf8;
        }
        .btn-logout {
            display: inline-block;
            background-color: #ef4444;
            color: white;
            text-decoration: none;
            padding: 10px 20px;
            font-weight: 600;
            border-radius: 6px;
            transition: background-color 0.2s;
        }
        .btn-logout:hover {
            background-color: #dc2626;
        }
    </style>
</head>
<body>
    <div class="container">
        <h1>Enterprise Legacy Portal</h1>
        <p>Welcome! You have successfully signed in using Okta Federated Single Sign-On.</p>
        
        <div class="user-info">
            <p><strong>Local User ID:</strong> <%= userId %></p>
            <p><strong>Username:</strong> <%= username %></p>
            <p><strong>Display Name:</strong> <%= Session("DisplayName") %></p>
            <p><strong>User Type:</strong> <%= Session("UserType") %></p>
            <p><strong>Email Address:</strong> <%= email %></p>
        </div>

        <p><a href="Logout.asp" class="btn-logout">Logout (SLO)</a></p>
    </div>
</body>
</html>
