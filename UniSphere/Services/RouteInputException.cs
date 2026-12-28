namespace UniSphere.Services;

public sealed class RouteInputException(string resourceKey, params object[] arguments)
    : ArgumentException(string.Format(System.Globalization.CultureInfo.InvariantCulture, resourceKey, arguments))
{
    public string ResourceKey { get; } = resourceKey;
    public object[] Arguments { get; } = arguments;
}
