using System.Security.Cryptography;
using System.Text;

namespace TherapieTerminPlaner
{
    public static class PasswordProtector
    {
        public static string Protect(string password)
        {
            if (string.IsNullOrEmpty(password))
            {
                return "";
            }

            byte[] plainBytes = Encoding.UTF8.GetBytes(password);
            byte[] protectedBytes = ProtectedData.Protect(
                plainBytes,
                optionalEntropy: null,
                scope: DataProtectionScope.CurrentUser
            );

            return Convert.ToBase64String(protectedBytes);
        }

        public static string Unprotect(string encryptedPassword)
        {
            if (string.IsNullOrWhiteSpace(encryptedPassword))
            {
                return "";
            }

            try
            {
                byte[] protectedBytes = Convert.FromBase64String(encryptedPassword);
                byte[] plainBytes = ProtectedData.Unprotect(
                    protectedBytes,
                    optionalEntropy: null,
                    scope: DataProtectionScope.CurrentUser
                );

                return Encoding.UTF8.GetString(plainBytes);
            }
            catch
            {
                return "";
            }
        }
    }
}
