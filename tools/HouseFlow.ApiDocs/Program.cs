using HouseFlow.ApiDocs;

// Usage: HouseFlow.ApiDocs <path to specs/openapi.yaml> <output directory>
if (args.Length != 2)
{
    Console.Error.WriteLine("Usage: HouseFlow.ApiDocs <openapi.yaml> <output directory>");
    return 2;
}

try
{
    ApiDocsGenerator.Generate(args[0], args[1]);
    Console.WriteLine($"API docs generated in {args[1]}");
    return 0;
}
catch (ApiDocsException ex)
{
    // MSBuild error format: surfaces as an error of the Web build, not as raw output of a failed command.
    Console.Error.WriteLine($"HouseFlow.ApiDocs : error APIDOCS01: {ex.Message}");
    return 1;
}
