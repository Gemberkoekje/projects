using FluentValidation;
using Qowaiv.Validation.Fluent;

namespace Zeef.core.Validators;

internal sealed class SoftwareDownloadValidator : ModelValidator<SoftwareDownload>
{
    public SoftwareDownloadValidator()
    {
        RuleFor(d => d.Category).NotEqual(Category.None).WithMessage("Kies software of een game.");
        RuleFor(d => d.Release.Title).NotEmpty().WithMessage("De release heeft geen naam.");
        RuleFor(d => d.Release)
            .Must(r => !string.IsNullOrWhiteSpace(r.DownloadUrl) || !string.IsNullOrWhiteSpace(r.MagnetUrl))
            .WithMessage("De release heeft geen downloadlink.");
    }
}
