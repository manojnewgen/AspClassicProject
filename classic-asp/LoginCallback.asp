<%@ Language=VBScript %>
<% Option Explicit %>
<!--#include file="db_connect.asp"-->
<%
' Enable robust error handling to display descriptive errors instead of generic IIS 500 page
On Error Resume Next

Dim conn, rs, cmd, token, email, localUserId, sql, errMsg

token = Request.QueryString("token")

' 1. Validate token format (GUID length is 36)
If Len(token) <> 36 Then
    Response.Write "<html><body><h3>Authentication Failed</h3><p>Invalid authentication token format.</p></body></html>"
    Response.End
End If

Set conn = GetConnection()
If Err.Number <> 0 Then
    Response.Write "<html><body><h3>Authentication Error</h3><p>Database connection failed. Details: " & Server.HTMLEncode(Err.Description) & "</p></body></html>"
    Response.End
End If

' 2. Retrieve claims and enforce expiration check in a transaction block
conn.BeginTrans
If Err.Number <> 0 Then
    Response.Write "<html><body><h3>Authentication Error</h3><p>Failed to begin database transaction. Details: " & Server.HTMLEncode(Err.Description) & "</p></body></html>"
    Response.End
End If

sql = "SELECT Email, UserType, DisplayName FROM dbo.WebSessions WHERE Token = ? AND ExpiresAt > GETDATE()"
Set cmd = Server.CreateObject("ADODB.Command")
Set cmd.ActiveConnection = conn
cmd.CommandText = sql
cmd.CommandType = 1 ' adCmdText

' Prevent SQL Injection using Parameterized Queries
cmd.Parameters.Append cmd.CreateParameter("@Token", 200, 1, 64, token) ' 200 = adVarChar

Set rs = cmd.Execute()
If Err.Number <> 0 Then
    conn.RollbackTrans
    errMsg = "SQL query failed on WebSessions lookup. Details: " & Server.HTMLEncode(Err.Description)
    Response.Write "<html><body><h3>Authentication Error</h3><p>" & errMsg & "</p></body></html>"
    Response.End
End If

Dim userType, displayName
If rs.EOF Then
    conn.RollbackTrans
    Response.Write "<html><body><h3>Authentication Failed</h3><p>The single-use token has expired or is invalid.</p></body></html>"
    Response.End
Else
    email = rs("Email")
    userType = rs("UserType")
    displayName = rs("DisplayName")
    
    ' Close the SELECT recordset before executing another command on the same connection
    rs.Close
    Set rs = Nothing
    
    ' 3. Immediately delete token to enforce single-use constraint (Zero Trust)
    Dim deleteCmd
    Set deleteCmd = Server.CreateObject("ADODB.Command")
    Set deleteCmd.ActiveConnection = conn
    deleteCmd.CommandText = "DELETE FROM dbo.WebSessions WHERE Token = ?"
    deleteCmd.Parameters.Append deleteCmd.CreateParameter("@Token", 200, 1, 64, token)
    deleteCmd.Execute()
    If Err.Number <> 0 Then
        conn.RollbackTrans
        errMsg = "Failed to delete session token. Details: " & Server.HTMLEncode(Err.Description)
        Response.Write "<html><body><h3>Authentication Error</h3><p>" & errMsg & "</p></body></html>"
        Response.End
    End If
    
    conn.CommitTrans
    If Err.Number <> 0 Then
        errMsg = "Failed to commit transaction. Details: " & Server.HTMLEncode(Err.Description)
        Response.Write "<html><body><h3>Authentication Error</h3><p>" & errMsg & "</p></body></html>"
        Response.End
    End If
    
    ' 4. Lookup the mapped user in database
    Dim mappingCmd
    Set mappingCmd = Server.CreateObject("ADODB.Command")
    Set mappingCmd.ActiveConnection = conn
    mappingCmd.CommandText = "SELECT u.UserId, u.Username, u.Email, u.FirstName, u.LastName " & _
                             "FROM dbo.IdentityProviderMapping m " & _
                             "JOIN dbo.Users u ON m.LocalUserId = u.UserId " & _
                             "WHERE m.ProviderNameID = ? AND u.IsActive = 1"
    mappingCmd.Parameters.Append mappingCmd.CreateParameter("@ProviderNameID", 200, 1, 256, email)
    
    Set rs = mappingCmd.Execute()
    If Err.Number <> 0 Then
        errMsg = "SQL query failed on IdentityProviderMapping lookup. Details: " & Server.HTMLEncode(Err.Description)
        Response.Write "<html><body><h3>Authentication Error</h3><p>" & errMsg & "</p></body></html>"
        Response.End
    End If
    
    If rs.EOF Then
        ' Fallback JIT match: check if a user with this email exists but is not mapped yet
        Dim userCmd
        Set userCmd = Server.CreateObject("ADODB.Command")
        Set userCmd.ActiveConnection = conn
        userCmd.CommandText = "SELECT UserId, Username, Email, IsActive FROM dbo.Users WHERE Email = ? AND IsActive = 1"
        userCmd.Parameters.Append userCmd.CreateParameter("@Email", 200, 1, 256, email)
        Set rs = userCmd.Execute()
        
        If Err.Number <> 0 Then
            errMsg = "SQL query failed on Users lookup. Details: " & Server.HTMLEncode(Err.Description)
            Response.Write "<html><body><h3>Authentication Error</h3><p>" & errMsg & "</p></body></html>"
            Response.End
        End If
        
        If rs.EOF Then
            Response.Write "<html><body><h3>Access Denied</h3><p>Your user account is not registered. Please contact your administrator.</p></body></html>"
            Response.End
        Else
            localUserId = rs("UserId")
            
            ' Close the SELECT recordset before executing INSERT on the same connection
            rs.Close
            Set rs = Nothing
            
            ' Establish mapping dynamically (JIT Migration mapping)
            Dim insertCmd
            Set insertCmd = Server.CreateObject("ADODB.Command")
            Set insertCmd.ActiveConnection = conn
            insertCmd.CommandText = "INSERT INTO dbo.IdentityProviderMapping (LocalUserId, ProviderName, ProviderNameID) VALUES (?, 'Okta', ?)"
            insertCmd.Parameters.Append insertCmd.CreateParameter("@LocalUserId", 3, 1, , localUserId) ' 3 = adInteger
            insertCmd.Parameters.Append insertCmd.CreateParameter("@ProviderNameID", 200, 1, 256, email)
            insertCmd.Execute()
            
            If Err.Number <> 0 Then
                errMsg = "Failed to create user mapping. Details: " & Server.HTMLEncode(Err.Description)
                Response.Write "<html><body><h3>Authentication Error</h3><p>" & errMsg & "</p></body></html>"
                Response.End
            End If
        End If
    Else
        localUserId = rs("UserId")
        
        ' Close the recordset before cleanup
        rs.Close
        Set rs = Nothing
    End If
    
    ' 5. Establish legacy VBScript Session variables
    Session("UserId") = localUserId
    Session("Email") = email
    Session("UserType") = userType
    Session("DisplayName") = displayName
    
    ' 6. Clean up resources
    Set cmd = Nothing
    conn.Close
    Set conn = Nothing
    
    ' Restore normal error handling before redirect
    On Error GoTo 0
    
    ' 7. Redirect to portal home
    Response.Redirect "Default.asp"
End If

' Restore normal error handling at page end
On Error GoTo 0
%>
