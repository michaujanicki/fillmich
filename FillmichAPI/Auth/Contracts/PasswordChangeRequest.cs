namespace FillmichAPI.Auth.Contracts;

public record PasswordChangeRequest(
    string OldPassword,
    string NewPassword
);