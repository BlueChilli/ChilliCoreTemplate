using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Data.Common;
using System.Threading;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Data;

//Workaround for https://github.com/dotnet/efcore/issues/32301: JSON column queries use 'strict $.' paths, which throw
//when a property is missing from older JSON documents. Rewrite them to 'lax $.' so a missing property reads as null.
public class JSONCommandInterceptor : DbCommandInterceptor
{
    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result)
    {
        RemoveJSONStrictCommand(command);
        return base.ReaderExecuting(command, eventData, result);
    }

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        RemoveJSONStrictCommand(command);
        return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
    }

    private static void RemoveJSONStrictCommand(DbCommand command)
    {
        if (command.CommandText.Contains("'strict $."))
            command.CommandText = command.CommandText.Replace("'strict $.", "'lax $.");
    }
}
