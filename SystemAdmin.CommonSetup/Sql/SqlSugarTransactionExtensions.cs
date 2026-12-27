using SqlSugar;

namespace SystemAdmin.CommonSetup.Sql
{
    /// <summary>
    /// SqlSugar 事务封装：自动开启/提交，异常时回滚后原样抛出
    /// </summary>
    public static class SqlSugarTransactionExtensions
    {
        public static async Task<T> ExecuteInTranAsync<T>(this SqlSugarScope db, Func<Task<T>> action)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(action);

            await db.BeginTranAsync();
            try
            {
                var result = await action();
                await db.CommitTranAsync();
                return result;
            }
            catch
            {
                await db.RollbackTranAsync();
                throw;
            }
        }

        public static async Task ExecuteInTranAsync(this SqlSugarScope db, Func<Task> action)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(action);

            await db.BeginTranAsync();
            try
            {
                await action();
                await db.CommitTranAsync();
            }
            catch
            {
                await db.RollbackTranAsync();
                throw;
            }
        }
    }
}
