namespace FillmichAPI.Auth.Services;

public static class PasswordValidator
{
    public static string? ReasonInvalid(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            return "Password can't be empty";
        }

        if (password.Length is < 12)
        {
            return "Password must be at least 12 characters long";
        }

        if (password.Length > 128)
        {
            return "Password must be at most 128 characters long";
        }

        return null;
    }

    public static bool IsValid(string password)
    {
        return ReasonInvalid(password) is null;
    }
}
