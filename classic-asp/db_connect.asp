<%
' Module-level cache to prevent VBScript COM reference from being prematurely released
' when GetConnection function returns (known VBScript issue with ADODB.Connection)
Dim m_ConnCache

Function GetConnection()
    Dim conn, connStr
    Set conn = Server.CreateObject("ADODB.Connection")
    
    ' Use modern ODBC Driver 17 which natively supports LocalDB
    connStr = "Driver={ODBC Driver 17 for SQL Server};Server=(localdb)\MSSQLLocalDB;Database=PortalDB;Trusted_Connection=Yes;TrustServerCertificate=Yes;"
    
    On Error Resume Next
    Dim errNum, errDesc, errSource
    conn.Open connStr
    
    ' Check if connection opened successfully
    If conn.State = 0 Then
        errNum = Err.Number
        errDesc = Err.Description
        errSource = Err.Source
    End If
    On Error GoTo 0
    
    If conn.State = 0 Then
        Response.Write "<html><body>"
        Response.Write "<h3>Database Connection Failed</h3>"
        Response.Write "<p>The Classic ASP application could not connect to SQL Server LocalDB at <code>(localdb)\MSSQLLocalDB</code>.</p>"
        Response.Write "<p><strong>SQL Error Details:</strong></p>"
        Response.Write "<ul>"
        Response.Write "<li><strong>Error Number:</strong> " & errNum & "</li>"
        Response.Write "<li><strong>Description:</strong> " & errDesc & "</li>"
        Response.Write "<li><strong>Source:</strong> " & errSource & "</li>"
        
        ' Print the active Windows process username for IIS
        On Error Resume Next
        Dim wshNetwork
        Set wshNetwork = CreateObject("WScript.Network")
        Response.Write "<li><strong>IIS Process User:</strong> " & wshNetwork.UserName & "</li>"
        On Error GoTo 0
        
        Response.Write "</ul>"
        Response.Write "<p><strong>Common Cause:</strong> The IIS Application Pool runs under a built-in identity (e.g., <code>ApplicationPoolIdentity</code>) that lacks access to your personal LocalDB pipes. Please change the Application Pool identity in IIS to your Windows account.</p>"
        Response.Write "</body></html>"
        Response.End
    End If
    
    ' Store in module-level variable to keep the COM reference alive after function exit
    Set m_ConnCache = conn
    Set GetConnection = conn
End Function
%>
