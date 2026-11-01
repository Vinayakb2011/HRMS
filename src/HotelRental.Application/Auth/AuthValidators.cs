using FluentValidation;
using HotelRental.Application.Security;
using HotelRental.Contracts.Auth;
using HotelRental.Contracts.Users;

namespace HotelRental.Application.Auth;

public sealed class LoginRequestValidator : AbstractValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password).NotEmpty().MaximumLength(256);
    }
}

public sealed class ChangePasswordRequestValidator : AbstractValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty();
        RuleFor(x => x.NewPassword).NotEmpty().MaximumLength(256)
            .NotEqual(x => x.CurrentPassword).WithMessage("The new password must differ from the current password.");
    }
}

public sealed class CreateUserRequestValidator : AbstractValidator<CreateUserRequest>
{
    public CreateUserRequestValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.DisplayName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Roles).NotEmpty();
        RuleForEach(x => x.Roles).Must(role => Roles.All.Contains(role)).WithMessage("Unknown role '{PropertyValue}'.");
        RuleFor(x => x.TemporaryPassword).NotEmpty().MaximumLength(256);
    }
}

public sealed class UpdateUserRolesRequestValidator : AbstractValidator<UpdateUserRolesRequest>
{
    public UpdateUserRolesRequestValidator()
    {
        RuleFor(x => x.Roles).NotEmpty();
        RuleForEach(x => x.Roles).Must(role => Roles.All.Contains(role)).WithMessage("Unknown role '{PropertyValue}'.");
    }
}

public sealed class ResetUserPasswordRequestValidator : AbstractValidator<ResetUserPasswordRequest>
{
    public ResetUserPasswordRequestValidator() => RuleFor(x => x.TemporaryPassword).NotEmpty().MaximumLength(256);
}
