<%
' Prevent caching of authenticated pages for security reasons
Response.Buffer = True
Response.ExpiresAbsolute = Now() - 1
Response.Expires = 0
Response.CacheControl = "no-cache"
Response.AddHeader "Pragma", "no-cache"

If Session("UserId") = "" Then
    Response.Redirect "Login.asp"
    Response.End
End If
%>
