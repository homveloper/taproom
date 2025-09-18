using StackExchange.Redis;

namespace Taproom.Repositories.Redis;

public interface IRedisConnectionFactory
{
    IConnectionMultiplexer GetConnection();
    IDatabase GetDatabase(int database = -1);
}

public class RedisConnectionFactory : IRedisConnectionFactory, IDisposable
{
    private readonly Lazy<IConnectionMultiplexer> _connection;

    public RedisConnectionFactory(string connectionString)
    {
        _connection = new Lazy<IConnectionMultiplexer>(() =>
            ConnectionMultiplexer.Connect(connectionString));
    }

    public IConnectionMultiplexer GetConnection() => _connection.Value;

    public IDatabase GetDatabase(int database = -1) => GetConnection().GetDatabase(database);

    public void Dispose()
    {
        if (_connection.IsValueCreated)
        {
            _connection.Value.Dispose();
        }
    }
}