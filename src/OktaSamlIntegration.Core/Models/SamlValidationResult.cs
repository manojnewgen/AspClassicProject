using System;

namespace OktaSamlIntegration.Core.Models
{
    public class SamlValidationResult
    {
        public bool IsValid { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public string ErrorCode { get; set; } = string.Empty;
        public SamlUserIdentity? Identity { get; set; }
        public Exception? Exception { get; set; }

        public static SamlValidationResult Success(SamlUserIdentity identity)
        {
            return new SamlValidationResult
            {
                IsValid = true,
                Identity = identity
            };
        }

        public static SamlValidationResult Failure(string message, string errorCode, Exception? ex = null)
        {
            return new SamlValidationResult
            {
                IsValid = false,
                ErrorMessage = message,
                ErrorCode = errorCode,
                Exception = ex
            };
        }
    }
}
