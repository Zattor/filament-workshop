namespace FilamentWorkshop.Core;

public interface IUnitOfWork
{
    /// <summary>
    /// Runs the work so that it takes effect as a whole or not at all, and never interleaved
    /// with other such work.
    /// </summary>
    Task<T> InTransactionAsync<T>(Func<Task<T>> work);
}
