
# AcxiomCRM — Customer Relationship Management System

A web-based Customer Relationship Management (CRM) application developed using ASP.NET Core MVC and MySQL. AcxiomCRM provides a centralized platform for managing customers, leads, sales opportunities, follow-ups, activities and sales teams with secure role-based access control.

## Features

- **Dashboard:** Customer statistics, lead tracking, opportunity statistics, pipeline value, revenue indicators and interactive charts.
- **Customer Management:** Create, view, update, search and deactivate customer records.
- **Lead Management:** Track lead status, expected value, assigned users and convert qualified leads into customers.
- **Opportunity Management:** Manage sales opportunities, deal stages, probability, amount and expected closing dates.
- **Follow-Up Management:** Schedule and track customer and lead follow-ups.
- **Activity Management:** Manage calls, meetings, emails and tasks.
- **User Management:** Create users, change roles, activate/deactivate accounts and reset passwords.
- **Team Management:** Assign sales executives to managers.
- **Audit Logs:** Track authentication events, record changes and administrative operations.
- **Reports:** Generate business reports with filtering, pagination and CSV export.
- **REST APIs:** Access customer, lead and opportunity data through authenticated API endpoints.

## Technology Stack

| Component | Technology |
|---|---|
| Backend | C#, ASP.NET Core MVC |
| Framework | .NET 8 |
| Frontend | Razor Views, HTML5, CSS3, JavaScript |
| UI Framework | Bootstrap |
| Database | MySQL |
| ORM | Entity Framework Core 8 |
| Database Provider | Pomelo MySQL |
| Authentication | ASP.NET Core Identity |
| Data Visualization | Chart.js |
| Version Control | Git and GitHub |
| Development Environment | Visual Studio Code |

## System Architecture

The application follows the Model-View-Controller (MVC) architecture.

- **Models:** Represent database entities and application data.
- **Views:** Provide the user interface using Razor templates.
- **Controllers:** Handle HTTP requests and business operations.
- **Services:** Manage access control and audit logging.
- **Data Layer:** Handles database operations using Entity Framework Core.
- **DTOs:** Define API request and response structures.

## Role-Based Access Control

The application supports three user roles:

| Feature | Admin | Manager | Sales Executive |
|---|---|---|---|
| Dashboard | All Records | Team and Own | Assigned Records |
| Customer Management | Full Access | Team and Own | Assigned Records |
| Lead Management | Full Access | Team and Own | Assigned Records |
| Opportunity Management | Full Access | Team and Own | Assigned Records |
| Follow-Ups | Full Access | Team and Own | Assigned Records |
| Activities | Full Access | Team and Own | Assigned Records |
| User Management | Yes | No | No |
| Team Management | Yes | No | No |
| Password Reset for Users | Yes | No | No |
| Audit Logs | Yes | No | No |
| Reports | All Reports | Permitted Reports | Permitted Reports |

Public self-registration is disabled. New CRM accounts are created by authorized administrators.

## Project Structure

```text
AcxiomCRM/
├── Areas/
│   └── Identity/
├── Controllers/
│   └── Api/
├── Data/
│   ├── ApplicationDbContext.cs
│   └── IdentitySeeder.cs
├── DTOs/
├── Migrations/
├── Models/
├── Services/
│   ├── CrmAccessService.cs
│   ├── AuditService.cs
│   └── AuditInterceptor.cs
├── Views/
├── wwwroot/
│   ├── css/
│   ├── js/
│   └── lib/
├── Properties/
├── Program.cs
├── appsettings.json
├── AcxiomCRM.csproj
├── .gitignore
└── README.md
```

## Database Design

The application uses MySQL as its relational database.

### Main Database Entities

| Entity | Description |
|---|---|
| Customers | Customer information and ownership |
| Leads | Potential customers and lead status |
| Opportunities | Sales deals and pipeline information |
| FollowUps | Scheduled customer interactions |
| Activities | Calls, meetings, emails and tasks |
| AuditLogs | Application and security audit records |
| TeamMembers | Manager and sales executive relationships |
| AspNetUsers | User authentication information |
| AspNetRoles | Application roles |
| AspNetUserRoles | User-role relationships |

The database schema is managed using Entity Framework Core migrations.

## Installation and Setup

### Prerequisites

Ensure the following software is installed:

- .NET 8 SDK
- MySQL Server
- MySQL Workbench (optional)
- Git
- Visual Studio Code or Visual Studio

### Step 1: Clone the Repository

```bash
git clone https://github.com/NikhilRajput-101/AcxiomCRM.git
cd AcxiomCRM
```

### Step 2: Restore Dependencies

```bash
dotnet restore
```

### Step 3: Create MySQL Database

Open MySQL Workbench and execute:

```sql
CREATE DATABASE IF NOT EXISTS acxiomcrm
CHARACTER SET utf8mb4;
```

### Step 4: Configure Database Connection

Initialize .NET User Secrets if not already initialized:

```bash
dotnet user-secrets init
```

Configure the MySQL connection string:

```bash
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Port=3306;Database=acxiomcrm;User=YOUR_DB_USER;Password=YOUR_DB_PASSWORD;"
```

Replace `YOUR_DB_USER` and `YOUR_DB_PASSWORD` with your MySQL credentials.

Never commit actual database credentials to GitHub.

### Step 5: Configure Initial User Passwords

The application automatically creates initial role-based accounts using the Identity Seeder.

```bash
dotnet user-secrets set "SeedUsers:Admin:Password" "YOUR_ADMIN_PASSWORD"

dotnet user-secrets set "SeedUsers:Manager:Password" "YOUR_MANAGER_PASSWORD"

dotnet user-secrets set "SeedUsers:SalesExecutive:Password" "YOUR_SALES_PASSWORD"
```

Replace the placeholders with strong and unique passwords.

Password requirements:

- Minimum 8 characters
- At least one uppercase letter
- At least one lowercase letter
- At least one number
- At least one special character

### Initial User Accounts

| Role | Email |
|---|---|
| Admin | admin@acxiomcrm.com |
| Manager | manager@acxiomcrm.com |
| Sales Executive | salesexecutive@acxiomcrm.com |

Use the passwords configured through .NET User Secrets.

Existing account passwords are not automatically changed when seed configuration values are updated.

### Step 6: Install Entity Framework CLI

If the EF Core CLI is not already installed:

```bash
dotnet tool install --global dotnet-ef --version 8.0.34
```

### Step 7: Apply Database Migrations

```bash
dotnet ef database update -- --environment Development
```

### Step 8: Build the Application

```bash
dotnet build
```

### Step 9: Run the Application

Trust the local HTTPS development certificate:

```bash
dotnet dev-certs https --trust
```

Start the application:

```bash
dotnet run --launch-profile https
```

Open the HTTPS URL displayed in the terminal.

The default local development URL is typically:

```text
https://localhost:7196
```

## Dashboard

The CRM dashboard provides business insights through the following metrics:

- Total customers
- Total leads
- Open leads
- Total opportunities
- Open opportunities
- Won opportunities
- Lost opportunities
- Total pipeline value
- Won opportunity revenue
- Total follow-ups
- Pending follow-ups
- Total activities

### Dashboard Visualizations

- Lead status distribution
- Opportunity stage distribution
- Monthly sales trends

Dashboard data is restricted according to the authenticated user's role and record ownership.

## Lead Conversion Workflow

1. Create a new lead.
2. Assign the lead to a CRM user.
3. Update the lead status to Contacted.
4. Qualify the lead.
5. Convert the qualified lead into a customer.
6. Automatically update the lead status to Converted.

Duplicate customer email addresses and phone numbers are checked during conversion.

## REST API Documentation

### Customer APIs

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/customers` | Retrieve accessible customers |
| GET | `/api/customers/{id}` | Retrieve customer details |
| POST | `/api/customers` | Create a customer |
| PUT | `/api/customers/{id}` | Update a customer |
| DELETE | `/api/customers/{id}` | Deactivate a customer (Admin only) |

### Lead APIs

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/leads` | Retrieve accessible leads |
| GET | `/api/leads/{id}` | Retrieve lead details |
| POST | `/api/leads` | Create a lead |

### Opportunity APIs

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/opportunities` | Retrieve accessible opportunities |
| GET | `/api/opportunities/{id}` | Retrieve opportunity details |
| POST | `/api/opportunities` | Create an opportunity |

### Security API

| Method | Endpoint | Description |
|---|---|---|
| GET | `/api/antiforgery` | Retrieve an anti-forgery request token |

### API Authentication

API endpoints require an authenticated ASP.NET Core Identity session.

For POST, PUT and DELETE requests:

1. Authenticate using a valid CRM account.
2. Request `/api/antiforgery` using the same session.
3. Obtain the returned request token and header name.
4. Include the token in the specified request header.
5. Include the relevant authentication and anti-forgery cookies.
6. Use `Content-Type: application/json` for JSON request bodies.

### HTTP Status Codes

| Status Code | Description |
|---|---|
| 200 | Successful request |
| 201 | Resource created |
| 204 | Successful operation without response body |
| 400 | Invalid request or validation error |
| 401 | Authentication required |
| 403 | Access forbidden |
| 404 | Resource not found |
| 409 | Conflict, where handled |

## Reports and Analytics

The application provides the following reports:

1. Customer Report
2. Lead Report
3. Follow-Up Report
4. Opportunity Report
5. Sales Pipeline Report
6. Sales and Conversion Report
7. User Activity Report
8. Audit Log Report

Reporting features include:

- Search and filtering
- Date-range filtering
- Sorting
- Pagination
- CSV export
- Role-based data access
- Weighted pipeline calculation

### Weighted Pipeline Formula

```text
Weighted Value = Opportunity Amount × Probability / 100
```

## Security Features

- ASP.NET Core Identity authentication
- Secure password hashing
- Strong password policy
- Role-based authorization
- Record-level access control
- Account lockout after five failed login attempts
- Configured 15-minute temporary lockout
- Administrative account activation and deactivation
- Administrator-controlled password resets
- Session invalidation using security stamps
- HTTPS communication
- Secure HTTP-only authentication cookies
- Anti-forgery protection against CSRF
- Server-side input validation
- Entity Framework Core parameterized queries
- Audit logging
- Secure configuration using .NET User Secrets

## Audit Logging

The audit module records application-managed events including:

- Successful login
- Failed login
- Logout
- Record creation
- Record modification
- Record deletion
- Role changes
- Account security changes
- Administrator password resets

Audit records include available information such as user ID, action, entity name, record ID, old and new values, timestamp, IP address and operation result.

Passwords and password reset tokens are excluded from audit logging.

## Development Status

The repository contains the current development version of AcxiomCRM.

### Implemented Modules

- [x] Database configuration
- [x] Authentication and authorization
- [x] Role-based access control
- [x] Customer management
- [x] Lead management
- [x] Opportunity management
- [x] Follow-up management
- [x] Activity management
- [x] Dashboard and charts
- [x] Lead conversion
- [x] User management
- [x] Team management
- [x] Audit logging
- [x] REST API endpoints
- [x] Reports and CSV export
- [x] Administrator password reset

### Remaining Improvements

- [ ] Dashboard date-range filters
- [ ] Additional validation improvements
- [ ] Complete functional testing
- [ ] Complete security testing
- [ ] Production deployment configuration

Monthly sales charts currently use the expected close dates of won opportunities as an approximation.

## Future Enhancements

- Email notifications and reminders
- Advanced sales forecasting
- Automated follow-up notifications
- Advanced dashboard filters
- PDF report generation
- Cloud deployment
- Mobile application integration

## Author

**Nikhil Rajput**

GitHub: [NikhilRajput-101](https://github.com/NikhilRajput-101)

## Repository

[AcxiomCRM GitHub Repository](https://github.com/NikhilRajput-101/AcxiomCRM)

## License

This project is developed for academic and learning purposes.

Refer to the repository's license file, if provided, and applicable third-party dependency licenses before redistribution.
