using OpenAI.Chat;
using System.Data;
using System.Text.Json;
using System.Text.RegularExpressions;
using DocAskAPI.Services;
using DocAskAPI.Guards;
using DocAskAPI.Interfaces;

namespace DocAskAPI.Tools
{
    public class AgentTools
    {
        private readonly IDocumentService _docs;
        public AgentTools(IDocumentService docs) => _docs = docs;

        // ── 1. What tools the model can call ───────────────────────────────
        // The Definitions property defines the tools that the model can call.
        //  Each tool has a name, description, and JSON schema for its parameters.
        //  The model can call these tools by name, passing a JSON object that matches the schema.
        //  The ExecuteAsync method is called when the model calls a tool, and it dispatches to the appropriate method.
        //  The model can call these tools to list documents, search documents, or calculate expressions.
        //  The model can use these tools to answer questions about the user's uploaded documents, or to perform calculations.
        //  The model can call these tools by name, passing a JSON object that matches the schema.
        // The ExecuteAsync method is called when the model calls a tool, and it dispatches to the appropriate method.
        //  The model can call these tools to list documents, search documents, or calculate expressions.
        public IReadOnlyList<ChatTool> Definitions { get; } = new[]
        {
            ChatTool.CreateFunctionTool(
                functionName: "list_documents",
                functionDescription: "List the PDF documents the user has uploaded (file names and page counts).",
                functionParameters: BinaryData.FromString("""{"type":"object","properties":{}}""")),

            ChatTool.CreateFunctionTool(
                functionName: "search_documents",
                functionDescription: "Search the uploaded PDF documents and return the most relevant passages with file name and page number. Use this for any question about the content of the user's documents.",
                functionParameters: BinaryData.FromString("""
                    {
                      "type": "object",
                      "properties": {
                        "query": { "type": "string", "description": "What to look for, as a short search query" },
                        "document_name": { "type": "string", "description": "Optional: part of a file name, to search only that document" }
                      },
                      "required": ["query"]
                    }
                    """)),

            ChatTool.CreateFunctionTool(
                functionName: "calculate",
                functionDescription: "Evaluate an arithmetic expression using + - * / and parentheses. Always use this for maths instead of calculating yourself.",
                functionParameters: BinaryData.FromString("""
                    {
                      "type": "object",
                      "properties": {
                        "expression": { "type": "string", "description": "For example: 6000*5+1500*5" }
                      },
                      "required": ["expression"]
                    }
                    """))
        };

        // ── 2. What runs when the model asks for a tool ──────────────────────
        // The ExecuteAsync method is called when the model calls a tool , and it dispatches to the appropriate method.
        // It dispatches to the appropriate method based on the tool name.
        // It returns a string result that is sent back to the model.
        // The model can call these tools to list documents, search documents, or calculate expressions.
        // The model can call these tools by name, passing a JSON object that matches the schema

        public async Task<string> ExecuteAsync(string name, string argsJson, CancellationToken ct)
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(argsJson) ? "{}" : argsJson);
            var args = doc.RootElement;

            return name switch
            {
                "list_documents" => ListDocuments(),
                "search_documents" => await SearchDocumentsAsync(args, ct),
                "calculate" => Calculate(args),
                _ => $"Unknown tool: {name}"
            };
        }
        private string ListDocuments()
        {
            var docs = _docs.GetIndexedDocumentsAsync().Result;
            if (docs.Count == 0) return "No documents have been uploaded yet.";
            return string.Join("\n", docs.Select(d => $"- {d.FileName}"));
        }

        // Search the uploaded PDF documents and return the most relevant passages with file name and page number
        // The SearchDocumentsAsync method is called by the ExecuteAsync method when the model calls the
        // search_documents tool. It searches the user's uploaded PDF documents and returns the most relevant passages with file name and page number.
        // It uses the IDocumentService to perform the search, and returns a string result that
        // is sent back to the model. The model can use this tool to answer questions about the content of the user's documents.
        private async Task<string> SearchDocumentsAsync(JsonElement args, CancellationToken ct)
        {
            var query = args.GetProperty("query").GetString() ?? "";
            if (query.Length > 300) return "Query too long (max 300 characters).";

            string? documentName = args.TryGetProperty("document_name", out var d) ? d.GetString() : null;
            if (documentName is { Length: > 100 }) return "Document name too long.";

            var hits = await _docs.SearchAllAsync(query, documentName, top: 5, ct: ct);
            if (hits.Count == 0) return "No matching passages found.";

            return string.Join("\n\n", hits.Select(h =>
                $"[{h.FileName}, p. {h.Page}]\n{ToolResultGuard.CleanPassage(h.Text)}"));
        }

        // Evaluate an arithmetic expression using + - * / and parentheses
        // The Calculate method is called by the ExecuteAsync method when the model calls the calculate tool
        // It evaluates an arithmetic expression using + - * / and parentheses, and returns the result as a string.
        // It uses a DataTable to compute the expression, and returns a string result that is
        // sent back to the model. The model can use this tool to perform calculations instead of calculating itself.
        // It validates the expression to ensure it only contains digits, operators, brackets, and spaces, and returns an error message if the expression is invalid.
        // It also limits the length of the expression to 100 characters, and returns an error message if the expression is too long.
        private static string Calculate(JsonElement args)
        {
            var expression = args.GetProperty("expression").GetString() ?? "";
            if (expression.Length > 100) return "Expression too long (max 100 characters).";

            // Never trust model-written input: only digits, operators, brackets and spaces
            if (!Regex.IsMatch(expression, @"^[0-9+\-*/(). ]+$"))
                return "Only numbers and + - * / ( ) are allowed.";

            try
            {
                var result = new DataTable().Compute(expression, null);
                return $"{expression} = {result}";
            }
            catch (Exception)
            {
                return "That expression could not be calculated.";
            }
        }

    }
}
