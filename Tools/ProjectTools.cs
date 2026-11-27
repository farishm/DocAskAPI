using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace DocAskAPI.Tools
{
    public class ProjectTools
    {
        [KernelFunction]
        [Description("Provides the main steps for refactoring a legacy Visual Basic application into a C# application")]
        public string GetVisualBasicToCSharpRefactoringSteps()
        {
            return "1. Inventory the legacy application: identify projects, dependencies, business rules, integrations, " +
                   "database access, and high-risk Visual Basic features.\n" +
                   "2. Establish a safety net: capture current behavior, add characterization tests, and configure source control and automated builds.\n" +
                   "3. Define the target architecture: choose the .NET version, project structure, application boundaries, coding standards, and migration order.\n" +
                   "4. Create the C# foundation: create the projects, configure dependencies, logging, configuration, dependency injection, and shared models.\n" +
                   "5. Migrate incrementally: convert one bounded component at a time, keeping interfaces stable and using adapters where Visual Basic and C# must coexist.\n" +
                   "6. Refactor the converted code: replace legacy patterns with idiomatic C#, improve error handling, remove duplicated code, and separate concerns.\n" +
                   "7. Migrate data and integrations: verify database behavior, replace incompatible libraries, and test external service and file-system integrations.\n" +
                   "8. Validate continuously: run unit, integration, regression, performance, and security tests while comparing results with the legacy application.\n" +
                   "9. Deploy safely: use staged releases, monitoring, rollback procedures, documentation, and user acceptance testing before decommissioning the Visual Basic application.";
        }

        [KernelFunction]
        [Description("Gets the current delivery status of a project. Possible statuses are In Production, In QA, In Progress, Proposed, and Approved")]
        public string GetProjectStatus(
            [Description("The name of the project to check")] string projectName)
        {
            var status = projectName.Trim().ToLowerInvariant() switch
            {
                "legacy billing" => "In Production",
                "customer portal" => "In QA",
                "inventory modernization" => "In Progress",
                "reporting rewrite" => "Proposed",
                "payments upgrade" => "Approved",
                _ => "Proposed"
            };

            return $"{projectName}: {status}";
        }

        [KernelFunction]
        [Description("Gets the architecture details for a project")]
        public string GetProjectArchitecture(
            [Description("The name of the project whose architecture is needed")] string projectName)
        {
            var architecture = projectName.Trim().ToLowerInvariant() switch
            {
                "legacy billing" => "Legacy Billing: ASP.NET Core Web API with a layered architecture. " +
                    "Presentation, application, domain, and infrastructure layers. SQL Server is accessed through Entity Framework Core, " +
                    "with Azure Service Bus used for asynchronous billing events.",
                "customer portal" => "Customer Portal: React frontend with an ASP.NET Core REST API. " +
                    "The API uses clean architecture, Azure AD authentication, Entity Framework Core, SQL Server, and Redis for distributed caching.",
                "inventory modernization" => "Inventory Modernization: .NET worker services and REST APIs using a modular monolith architecture. " +
                    "PostgreSQL provides persistence, RabbitMQ handles integration events, and Docker is used for deployment.",
                "reporting rewrite" => "Reporting Rewrite: Proposed event-driven architecture with an ASP.NET Core API, background processing, " +
                    "a reporting database, and Power BI for dashboards.",
                "payments upgrade" => "Payments Upgrade: ASP.NET Core services following hexagonal architecture. " +
                    "Payment providers are accessed through ports and adapters, with Azure Key Vault for secrets and a SQL Server audit store.",
                _ => $"No architecture details found for project {projectName}."
            };

            return architecture;
        }

        [KernelFunction]
        [Description("Gets the current sprint status including open tasks and progress")]
        public string GetSprintStatus(
       [Description("The sprint number to check")] int sprintNumber)
        {
            // Real app: query Azure DevOps / Jira API here
            return $"Sprint {sprintNumber}: 8 tasks total, 5 open, 3 completed. " +
                   "2 tasks blocked. Sprint ends in 4 days. " +
                   "Velocity: 21 points. Remaining: 18 points.";
        }

        [KernelFunction]
        [Description("Gets the count of open bugs by severity for the current release")]
        public string GetBugCount()
        {
            // Real app: query your bug tracker here
            return "Open bugs: 2 Critical, 5 High, 12 Medium, 8 Low. " +
                   "Critical: payment timeout, session expiry. Both in progress.";
        }

        [KernelFunction]
        [Description("Gets all tasks assigned to a specific developer")]
        public string GetTasksByDeveloper(
            [Description("The developer name to look up")] string developerName)
        {
            return $"{developerName}'s tasks: " +
                   "1. Refactor OrderController (High, 8pts, In Progress), " +
                   "2. Add unit tests for PaymentService (Medium, 3pts, Open), " +
                   "3. Fix null ref in UserRepository (Critical, 2pts, Open).";
        }
    }
}
