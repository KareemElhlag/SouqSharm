using System.Globalization;
using System.Net;
using SouqSharm.Identity.Domain.Verification;
using SouqSharm.SharedKernel.Primitives;
using SouqSharm.SharedServices.Contracts.Notifications;

namespace SouqSharm.Identity.Application.Verification;

/// <summary>The texts of codes and security notices, in the user's language (ar/en/ru).</summary>
internal static class OtpMessages
{
    public static EmailMessage Email(OtpPurpose purpose, LanguageCode language, string to, string code, int minutes)
    {
        var (subject, line) = (purpose, language) switch
        {
            (OtpPurpose.PasswordReset, LanguageCode.Arabic) => ("إعادة تعيين كلمة مرور سوق شرم",
                $"رمز إعادة تعيين كلمة المرور هو {code}. صالح لمدة {minutes} دقائق. إذا لم تطلب ذلك فتجاهل الرسالة، ولن تتغير كلمة مرورك."),
            (OtpPurpose.PasswordReset, LanguageCode.Russian) => ("Сброс пароля SouqSharm",
                $"Код для сброса пароля: {code}. Действует {minutes} минут. Если вы не запрашивали сброс, проигнорируйте сообщение — пароль не изменится."),
            (OtpPurpose.PasswordReset, _) => ("Reset your SouqSharm password",
                $"Your password reset code is {code}. It expires in {minutes} minutes. If you didn't ask to reset your password, ignore this message — your password stays the same."),
            (_, LanguageCode.Arabic) => ("رمز التحقق من سوق شرم",
                $"رمز تأكيد بريدك الإلكتروني هو {code}. صالح لمدة {minutes} دقائق. إذا لم تطلبه فتجاهل هذه الرسالة."),
            (_, LanguageCode.Russian) => ("Код подтверждения SouqSharm",
                $"Ваш код для подтверждения электронной почты: {code}. Действует {minutes} минут. Если вы его не запрашивали, проигнорируйте это сообщение."),
            _ => ("Your SouqSharm verification code",
                $"Your code to verify your email is {code}. It expires in {minutes} minutes. If you didn't request it, ignore this message."),
        };

        return new EmailMessage(to, subject, Html(language, subject, line, code), line);
    }

    public static SmsMessage Sms(OtpPurpose purpose, LanguageCode language, string to, string code, int minutes, string webOtpDomain)
    {
        var text = (purpose, language) switch
        {
            (OtpPurpose.PasswordReset, LanguageCode.Arabic) => $"سوق شرم: رمز إعادة تعيين كلمة المرور {code}. صالح {minutes} دقائق. لا تشاركه مع أحد.",
            (OtpPurpose.PasswordReset, LanguageCode.Russian) => $"SouqSharm: код сброса пароля {code}. Действует {minutes} мин. Никому не сообщайте.",
            (OtpPurpose.PasswordReset, _) => $"SouqSharm: password reset code {code}. Valid {minutes} min. Do not share it.",
            (_, LanguageCode.Arabic) => $"سوق شرم: رمز التحقق {code}. صالح {minutes} دقائق. لا تشاركه مع أحد.",
            (_, LanguageCode.Russian) => $"SouqSharm: код подтверждения {code}. Действует {minutes} мин. Никому не сообщайте.",
            _ => $"SouqSharm: your verification code is {code}. Valid {minutes} min. Do not share it.",
        };

        // WebOTP / SMS autofill: the last line must be exactly "@domain #code".
        return new SmsMessage(to, $"{text}\n\n@{webOtpDomain} #{code}");
    }

    public static EmailMessage PasswordChanged(LanguageCode language, string to, DateTimeOffset at)
    {
        var time = at.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
        var (subject, line) = language switch
        {
            LanguageCode.Arabic => ("تم تغيير كلمة مرور حسابك في سوق شرم",
                $"تم تغيير كلمة المرور في {time} بتوقيت UTC. إذا لم تكن أنت، أعد تعيين كلمة المرور فوراً وتواصل مع الدعم."),
            LanguageCode.Russian => ("Пароль SouqSharm изменён",
                $"Ваш пароль был изменён {time} UTC. Если это были не вы, немедленно сбросьте пароль и обратитесь в поддержку."),
            _ => ("Your SouqSharm password was changed",
                $"Your password was changed on {time} UTC. If this wasn't you, reset your password now and contact support."),
        };

        return new EmailMessage(to, subject, Html(language, subject, line, code: null), line);
    }

    private static string Html(LanguageCode language, string title, string line, string? code)
    {
        var direction = language == LanguageCode.Arabic ? "rtl" : "ltr";
        var codeBlock = code is null
            ? string.Empty
            : $"<p style=\"font-size:32px;font-weight:bold;letter-spacing:8px;margin:24px 0\" dir=\"ltr\">{WebUtility.HtmlEncode(code)}</p>";
        return $"""
            <!DOCTYPE html>
            <html lang="{language.ToIsoCode()}" dir="{direction}">
            <body style="font-family:Arial,Tahoma,sans-serif;color:#1f2937;max-width:520px;margin:auto;padding:24px">
            <h2 style="margin-top:0">{WebUtility.HtmlEncode(title)}</h2>
            {codeBlock}
            <p>{WebUtility.HtmlEncode(line)}</p>
            <p style="color:#6b7280;font-size:12px">SouqSharm</p>
            </body>
            </html>
            """;
    }
}
