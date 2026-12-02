using Amazon;
using Amazon.Runtime;
using Amazon.Runtime.CredentialManagement;
using Amazon.S3;

namespace Photo.Admin.Backend.Services
{
    public static class AwsS3Configuration
    {
        public static IAmazonS3 ConfigureS3Client(IConfiguration configuration)
        {
            var awsSection = configuration.GetSection("AWS");
            string profile = awsSection["Profile"];
            string profilesLocation = awsSection["ProfilesLocation"];
            string region = configuration["AWS:Region"];

            // FIX: fail loudly and specifically if the file isn't where config says it is,
            // instead of silently falling through to a credential-less client.
            if (!File.Exists(profilesLocation))
            {
                throw new InvalidOperationException(
                    $"AWS credentials file not found at '{profilesLocation}'. " +
                    $"Check AWS:ProfilesLocation in appsettings.json.");
            }

            var chain = new CredentialProfileStoreChain(profilesLocation);

            if (!chain.TryGetAWSCredentials(profile, out var awsCredentials))
            {
                // FIX: throw instead of falling back to new AmazonS3Client(region) with
                // no credentials — that fallback is what produced your 4-exception error,
                // because it triggers the SDK's *default* chain (env vars / EC2 metadata /
                // ~/.aws "default" profile), which has nothing to do with your credentials.txt.
                throw new InvalidOperationException(
                    $"Profile '{profile}' not found in credentials file '{profilesLocation}'. " +
                    $"Check the profile name in appsettings.json matches a [{profile}] section in the file.");
            }

            var immutable = awsCredentials.GetCredentials();

            if (string.IsNullOrEmpty(immutable.AccessKey) || string.IsNullOrEmpty(immutable.SecretKey))
            {
                throw new InvalidOperationException(
                    $"Profile '{profile}' in '{profilesLocation}' is missing aws_access_key_id or aws_secret_access_key.");
            }

            var credentials = new BasicAWSCredentials(immutable.AccessKey, immutable.SecretKey);
            return new AmazonS3Client(credentials, RegionEndpoint.GetBySystemName(region));
        }
    }
}