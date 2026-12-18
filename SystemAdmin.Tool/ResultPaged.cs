using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

/// <summary>
/// 分页返回结果，Data 内部保存数组快照，避免调用方后续修改原集合
/// </summary>
public readonly struct ResultPaged<T> : IResultStatus
{
    private readonly T[]? _data;

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int Code { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Message { get; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public IReadOnlyList<T> Data => _data ?? Array.Empty<T>();

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public int TotalCount { get; }

    [JsonIgnore]
    public bool Succeeded => Code == 200;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ResultPaged(int code, T[]? dataSnapshot, int totalCount, string? message)
    {
        Code = code;
        _data = dataSnapshot ?? Array.Empty<T>();
        TotalCount = totalCount >= 0 ? totalCount : 0;
        Message = message;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ResultPaged<T> Ok(IReadOnlyList<T> data, int totalCount, string? message = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        T[] snapshot = data.Count == 0 ? Array.Empty<T>() : CopyToArray(data);
        return new ResultPaged<T>(200, snapshot, totalCount, message);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ResultPaged<T> Failure(int code, string message)
    {
        return new ResultPaged<T>(code, Array.Empty<T>(), 0, message);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ResultPaged<T> Failure(string message)
    {
        return new ResultPaged<T>(500, Array.Empty<T>(), 0, message);
    }

    private static T[] CopyToArray(IReadOnlyList<T> list)
    {
        int count = list.Count;
        T[] array = new T[count];
        for (int i = 0; i < count; i++)
        {
            array[i] = list[i];
        }
        return array;
    }
}
