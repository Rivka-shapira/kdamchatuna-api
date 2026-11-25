namespace KdamChatuna.Core.Common;

public enum ResultStatus
{
    Ok = 200, Created = 201, NoContent = 204, BadRequest = 400,
    Unauthorized = 401, Forbidden = 403, NotFound = 404, Conflict = 409, Error = 500
}

public class Result
{
    public bool IsSuccess { get; init; }
    public ResultStatus Status { get; init; }
    public string? Error { get; init; }

    public static Result Ok() => new() { IsSuccess = true, Status = ResultStatus.Ok };
    public static Result NoContent() => new() { IsSuccess = true, Status = ResultStatus.NoContent };
    public static Result BadRequest(string e) => new() { IsSuccess = false, Status = ResultStatus.BadRequest, Error = e };
    public static Result Unauthorized(string e) => new() { IsSuccess = false, Status = ResultStatus.Unauthorized, Error = e };
    public static Result Forbidden(string e) => new() { IsSuccess = false, Status = ResultStatus.Forbidden, Error = e };
    public static Result NotFound(string e) => new() { IsSuccess = false, Status = ResultStatus.NotFound, Error = e };
    public static Result Conflict(string e) => new() { IsSuccess = false, Status = ResultStatus.Conflict, Error = e };
}

public class Result<T> : Result
{
    public T? Value { get; init; }

    public static Result<T> Ok(T v) => new() { IsSuccess = true, Status = ResultStatus.Ok, Value = v };
    public static Result<T> Created(T v) => new() { IsSuccess = true, Status = ResultStatus.Created, Value = v };
    public static new Result<T> BadRequest(string e) => new() { IsSuccess = false, Status = ResultStatus.BadRequest, Error = e };
    public static new Result<T> Unauthorized(string e) => new() { IsSuccess = false, Status = ResultStatus.Unauthorized, Error = e };
    public static new Result<T> Forbidden(string e) => new() { IsSuccess = false, Status = ResultStatus.Forbidden, Error = e };
    public static new Result<T> NotFound(string e) => new() { IsSuccess = false, Status = ResultStatus.NotFound, Error = e };
    public static new Result<T> Conflict(string e) => new() { IsSuccess = false, Status = ResultStatus.Conflict, Error = e };
}