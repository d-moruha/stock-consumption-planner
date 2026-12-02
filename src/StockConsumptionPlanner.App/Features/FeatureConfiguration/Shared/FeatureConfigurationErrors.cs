namespace StockConsumptionPlanner.App.Features.FeatureConfiguration.Shared;

public enum FeatureConfigurationErrorCode
{
    Validation,
    StaleVersion
}

public sealed record FeatureConfigurationError(FeatureConfigurationErrorCode Code, string Message)
{
    public int StatusCode => Code switch
    {
        FeatureConfigurationErrorCode.Validation => StatusCodes.Status400BadRequest,
        _ => StatusCodes.Status409Conflict
    };

    public IResult ToHttpResult()
    {
        return Results.Problem(
            detail: Message,
            statusCode: StatusCode,
            title: Code.ToString(),
            extensions: new Dictionary<string, object?> { ["code"] = Code.ToString() });
    }

    public static FeatureConfigurationError Validation(string message) =>
        new(FeatureConfigurationErrorCode.Validation, message);

    public static FeatureConfigurationError StaleVersion() =>
        new(
            FeatureConfigurationErrorCode.StaleVersion,
            "The feature configuration was changed by someone else. Reload it and try again.");
}

public sealed record FeatureConfigurationResult<T>(T? Value, FeatureConfigurationError? Error)
{
    public bool IsSuccess => Error is null;

    public static FeatureConfigurationResult<T> Success(T value) => new(value, null);

    public static FeatureConfigurationResult<T> Failure(FeatureConfigurationError error) =>
        new(default, error);

    public static implicit operator FeatureConfigurationResult<T>(
        FeatureConfigurationError error) =>
        Failure(error);
}
