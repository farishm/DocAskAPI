using Microsoft.SemanticKernel;
using System.ComponentModel;

namespace DocAskAPI.Tools
{
    public class CompanyTools
    {
        [KernelFunction]
        [Description("Gets the contact details for a company department")]
        public string GetDepartmentContact(
            [Description("The department whose contact details are needed")] string department)
        {
            var contactDetails = department.Trim().ToLowerInvariant() switch
            {
                "it" or "information technology" => "Information Technology: Alex Morgan, it@company.com, +44 233440101",
                "hr" or "human resources" => "Human Resources: Jordan Lee, hr@company.com, +44 233440102",
                "finance" => "Finance: Taylor Smith, finance@company.com, +44 233440103",
                "sales" => "Sales: Casey Brown, sales@company.com, +44 233440104",
                "support" or "customer support" => "Customer Support: Riley Davis, support@company.com, +44 233440105",
                _ => $"No contact details found for the {department} department."
            };

            return contactDetails;
        }

        [KernelFunction]
        [Description("Gets the contact details for a company manager")]
        public string GetManagerContact(
            [Description("The name of the manager whose contact details are needed")] string managerName)
        {
            var contactDetails = managerName.Trim().ToLowerInvariant() switch
            {
                "alex morgan" => "Alex Morgan, IT Manager, it@company.com, +44 233440101",
                "jordan lee" => "Jordan Lee, HR Manager, hr@company.com, +44 233440102",
                "taylor smith" => "Taylor Smith, Finance Manager, finance@company.com, +44 233440103",
                "casey brown" => "Casey Brown, Sales Manager, sales@company.com, +44 233440104",
                "riley davis" => "Riley Davis, Customer Support Manager, support@company.com, +44 233440105",
                _ => $"No contact details found for manager {managerName}."
            };

            return contactDetails;
        }

        [KernelFunction]
        [Description("Gets the company details for a specified company")]
        public string GetCompanyInfo(
            [Description("The name of the company whose details are needed")] string companyName)
        {
            var companyDetails = companyName.Trim().ToLowerInvariant() switch
            {
                "contoso" => "Contoso: Technology company, headquartered in Seattle, USA. " +
                    "Website: https://www.contoso.com. Employees: 1,200.",
                "fabrikam" => "Fabrikam: Manufacturing and engineering company, headquartered in Chicago, USA. " +
                    "Website: https://www.fabrikam.com. Employees: 850.",
                "northwind" => "Northwind: Global food distribution company, headquartered in London, UK. " +
                    "Website: https://www.northwind.com. Employees: 2,500.",
                _ => $"No company details found for {companyName}."
            };

            return companyDetails;
        }

        [KernelFunction]
        [Description("Gets the products offered by a specified company")]
        public string GetCompanyProducts(
            [Description("The name of the company whose product details are needed")] string companyName)
        {
            var productDetails = companyName.Trim().ToLowerInvariant() switch
            {
                "contoso" => "Contoso products: Contoso Cloud Platform, Contoso Data Insights, " +
                    "Contoso Secure Gateway, and Contoso Developer Tools.",
                "fabrikam" => "Fabrikam products: Fabrikam Industrial Automation, Fabrikam Engineering Suite, " +
                    "Fabrikam Supply Chain Manager, and Fabrikam Service Hub.",
                "northwind" => "Northwind products: Northwind Fresh Foods, Northwind Distribution Manager, " +
                    "Northwind Supplier Portal, and Northwind Logistics Tracker.",
                _ => $"No product details found for {companyName}."
            };

            return productDetails;
        }

        [KernelFunction]
        [Description("Gets the services provided by a specified company")]
        public string GetCompanyServices(
            [Description("The name of the company whose service details are needed")] string companyName)
        {
            var serviceDetails = companyName.Trim().ToLowerInvariant() switch
            {
                "contoso" => "Contoso services: Cloud consulting, data migration, cybersecurity assessments, " +
                    "managed cloud operations, and developer training.",
                "fabrikam" => "Fabrikam services: Industrial consulting, equipment maintenance, system integration, " +
                    "process automation, and technical support.",
                "northwind" => "Northwind services: Food distribution, supply chain management, logistics planning, " +
                    "supplier onboarding, and inventory fulfillment.",
                _ => $"No service details found for {companyName}."
            };

            return serviceDetails;
        }

        [KernelFunction]
        [Description("Gets the contact information for a specified company")]
        public string GetCompanyContactInfo(
            [Description("The name of the company whose contact information is needed")] string companyName)
        {
            var contactDetails = companyName.Trim().ToLowerInvariant() switch
            {
                "contoso" => "Contoso contact information: Email: contact@contoso.com, " +
                    "Phone: +1-555-0201, Address: 100 Cloud Avenue, Seattle, WA.",
                "fabrikam" => "Fabrikam contact information: Email: contact@fabrikam.com, " +
                    "Phone: +1-555-0202, Address: 200 Industry Road, Chicago, IL.",
                "northwind" => "Northwind contact information: Email: contact@northwind.com, " +
                    "Phone: +44-20-5550-203, Address: 300 Harbour Street, London, UK.",
                _ => $"No contact information found for {companyName}."
            };

            return contactDetails;
        }
    }
}
