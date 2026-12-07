namespace Hookd.Application.Exceptions;

public sealed class ResponseBodyTooLargeException(long limitBytes)
    : IOException($"Response body exceeds the limit of {limitBytes} bytes.")
{
}
