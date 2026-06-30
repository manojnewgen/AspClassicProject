namespace OktaSamlIntegration.Core.Models
{
    public class AuthenticationResult
    {
        public bool Succeeded { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public string ErrorCode { get; set; } = string.Empty;
        public UserClaims? Claims { get; set; }

        public static AuthenticationResult Success(UserClaims claims) => 
            new() { Succeeded = true, Claims = claims };

        public static AuthenticationResult Failure(string message, string code) => 
            new() { Succeeded = false, ErrorMessage = message, ErrorCode = code };
    }
}
