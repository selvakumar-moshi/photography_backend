using MongoDB.Bson;
using MongoDB.Bson.Serialization.Conventions;
using MongoDB.Driver;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    public class MongoDbContext
    {
        private static int _conventionsRegistered;
        private readonly IMongoDatabase _database;

        public MongoDbContext(IConfiguration configuration, ILogger<MongoDbContext> logger)
        {
            RegisterConventions();

            var settings = configuration.GetSection("MongoDbSettings").Get<MongoDbSettings>()
                ?? throw new InvalidOperationException("MongoDbSettings not found in configuration");

            if (string.IsNullOrWhiteSpace(settings.ConnectionString))
                throw new InvalidOperationException("MongoDB connection string is not configured");
            if (string.IsNullOrWhiteSpace(settings.DatabaseName))
                throw new InvalidOperationException("MongoDB database name is not configured");

            var clientSettings = MongoClientSettings.FromConnectionString(settings.ConnectionString);
            clientSettings.ConnectTimeout = TimeSpan.FromSeconds(30);
            clientSettings.SocketTimeout = TimeSpan.FromSeconds(30);
            clientSettings.ServerSelectionTimeout = TimeSpan.FromSeconds(30);

            if (settings.ConnectionString.Contains("localhost") || settings.ConnectionString.Contains("127.0.0.1"))
                clientSettings.DirectConnection = true;

            var client = new MongoClient(clientSettings);
            _database = client.GetDatabase(settings.DatabaseName);

            try
            {
                _database.RunCommand<BsonDocument>(new BsonDocument("ping", 1));
                logger.LogInformation("MongoDB connection successful ({Database})", settings.DatabaseName);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Cannot connect to MongoDB: {ex.Message}", ex);
            }
        }

        public IMongoCollection<User> Users => _database.GetCollection<User>("users");
        public IMongoCollection<ContestPhoto> Photos => _database.GetCollection<ContestPhoto>("photos");
        public IMongoCollection<JuryScore> JuryScores => _database.GetCollection<JuryScore>("jury_scores");
        public IMongoCollection<ContestSettings> ContestSettings => _database.GetCollection<ContestSettings>("contest_settings");
        public IMongoCollection<Counter> Counters => _database.GetCollection<Counter>("counters");

        /// <summary>camelCase field names, enums stored as strings, unknown fields ignored.</summary>
        private static void RegisterConventions()
        {
            if (Interlocked.Exchange(ref _conventionsRegistered, 1) == 1) return;

            var pack = new ConventionPack
            {
                new CamelCaseElementNameConvention(),
                new EnumRepresentationConvention(BsonType.String),
                new IgnoreExtraElementsConvention(true)
            };
            ConventionRegistry.Register(
                "PhotoContestConventions",
                pack,
                t => t.Namespace?.StartsWith("Photo.Admin.Backend") == true);
        }
    }
}
