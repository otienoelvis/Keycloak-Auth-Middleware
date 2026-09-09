namespace AuthMan.Contract.Common;

public class PostgresDbSettings
{
    public required string DefaultConnection { get; set; }
    public required int PoolSize { get; set; }
}
