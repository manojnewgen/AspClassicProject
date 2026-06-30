using System;

namespace OktaSamlIntegration.Core.Exceptions
{
    public class SamlValidationException : Exception
    {
        public string ErrorCode { get; }

        public SamlValidationException(string message, string errorCode = "SAML_VALIDATION_ERROR", Exception? innerException = null)
            : base(message, innerException)
        {
            ErrorCode = errorCode;
        }
    }
}
