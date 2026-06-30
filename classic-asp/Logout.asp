<%@ Language=VBScript %>
<% Option Explicit %>
<%
Session.Abandon()
Response.Redirect "http://localhost:5098/Auth/Logout"
%>
