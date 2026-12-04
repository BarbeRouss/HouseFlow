namespace HouseFlow.ApiDocs;

/// <summary>The contract cannot produce a valid public documentation: the build must fail with this message.</summary>
public sealed class ApiDocsException(string message) : Exception(message);
