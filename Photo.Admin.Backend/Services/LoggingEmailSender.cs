using Photo.Admin.Backend.Interface;

namespace Photo.Admin.Backend.Services
{
    /// <summary>
    /// Placeholder until a real email provider (e.g. Amazon SES) is wired in.
    /// The reset link is only written to the log in Development — never in other environments,
    /// because the link grants account access.
    /// </summary>
    public class LoggingEmailSender : IEmailSender
    {
        private readonly ILogger<LoggingEmailSender> _logger;
        private readonly IWebHostEnvironment _env;

        public LoggingEmailSender(ILogger<LoggingEmailSender> logger, IWebHostEnvironment env)
        {
            _logger = logger;
            _env = env;
        }

        public Task SendPasswordResetAsync(string toEmail, string fullName, string resetLink, CancellationToken ct = default)
        {
            if (_env.IsDevelopment())
                _logger.LogInformation("[DEV] Password reset link for {Email}: {Link}", toEmail, resetLink);
            else
                _logger.LogWarning("Password reset requested but no email provider is configured. Register a real IEmailSender.");

            return Task.CompletedTask;
        }
    }
}
