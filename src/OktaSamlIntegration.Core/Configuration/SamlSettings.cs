using System;

namespace OktaSamlIntegration.Core.Configuration
{
    public enum UserLookupStrategy
    {
        Email,
        NameID
    }

    public enum OnboardingStrategy
    {
        Reject,
        AutoCreate,
        BusinessApproval
    }

    public class SamlSettings
    {
        public string IdentityMetadataUrl { get; set; } = string.Empty;
        public string Issuer { get; set; } = string.Empty; // IdP Entity ID
        public string Audience { get; set; } = string.Empty; // SP Entity ID
        public string AssertionConsumerServiceUrl { get; set; } = string.Empty; // ACS Callback URL
        public string IdpSingleSignOnUrl { get; set; } = string.Empty; // Okta SSO login URL
        public string IdpSingleLogoutUrl { get; set; } = string.Empty; // Okta SLO logout URL
        public string SigningCertificate { get; set; } = string.Empty; // Base64 public cert
        public UserLookupStrategy LookupStrategy { get; set; } = UserLookupStrategy.Email;
        public int ClockSkewSeconds { get; set; } = 300; // 5 minutes skew tolerance
        public bool AllowSelfSignedCertificate { get; set; } = false; // Bypass chain validation for dev
        public string RedirectUrlAfterLogin { get; set; } = "/Dashboard";
        public string RedirectUrlAfterLogout { get; set; } = "/";
        public string ClassicAspBaseUrl { get; set; } = "http://localhost:8080";

        // Claim Mapping Settings
        public string UserIdentifierSource { get; set; } = "Email"; // NameID, Email, EmployeeID, CustomClaim
        public string CustomClaimName { get; set; } = "employee_number";
        public string EmailClaimName { get; set; } = "email";
        public string FirstNameClaimName { get; set; } = "firstname";
        public string LastNameClaimName { get; set; } = "lastname";

        // Onboarding Settings
        public OnboardingStrategy OnboardingPolicy { get; set; } = OnboardingStrategy.Reject;
        public string OnboardingServiceUrl { get; set; } = string.Empty;

        // JWT Session Settings (if used as fallback)
        public string JwtIssuer { get; set; } = "OurIdentityServer";
        public string JwtAudience { get; set; } = "OurApplication";
        public string JwtSecretKey { get; set; } = "ASuperSecretKeyThatIsAtLeast32BytesLongForSigningJWTs!!";
        public int JwtExpiryMinutes { get; set; } = 60;
    }
}
