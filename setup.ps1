# Phase 0 : creation de la solution (a lancer a la racine du depot, PowerShell)
$ErrorActionPreference = "Stop"
dotnet new sln -n Vision
dotnet new classlib -n Vision.Domain -f net10.0
dotnet new classlib -n Vision.Application -f net10.0
dotnet new classlib -n Vision.Infrastructure -f net10.0
dotnet new wpf -n Vision.Desktop -f net10.0
dotnet new xunit -n Vision.Tests -f net10.0
dotnet sln add Vision.Domain/Vision.Domain.csproj Vision.Application/Vision.Application.csproj Vision.Infrastructure/Vision.Infrastructure.csproj Vision.Desktop/Vision.Desktop.csproj Vision.Tests/Vision.Tests.csproj
dotnet add Vision.Application reference Vision.Domain
dotnet add Vision.Infrastructure reference Vision.Application Vision.Domain
dotnet add Vision.Desktop reference Vision.Application Vision.Infrastructure Vision.Domain
dotnet add Vision.Tests reference Vision.Application Vision.Domain
dotnet add Vision.Infrastructure package Microsoft.EntityFrameworkCore.Sqlite --version 10.0.*
dotnet add Vision.Infrastructure package Microsoft.EntityFrameworkCore.Design --version 10.0.*
dotnet add Vision.Infrastructure package BCrypt.Net-Next
dotnet add Vision.Infrastructure package CsvHelper
dotnet add Vision.Infrastructure package QuestPDF
dotnet add Vision.Desktop package CommunityToolkit.Mvvm
dotnet add Vision.Desktop package Microsoft.Extensions.Hosting --version 10.0.*
dotnet add Vision.Desktop package Microsoft.EntityFrameworkCore.Design --version 10.0.*
dotnet add Vision.Desktop package LiveChartsCore.SkiaSharpView.WPF --prerelease
dotnet add Vision.Tests package FluentAssertions --version 6.12.2
dotnet tool update --global dotnet-ef --version 10.*
dotnet new gitignore
Remove-Item Vision.Domain/Class1.cs, Vision.Application/Class1.cs, Vision.Infrastructure/Class1.cs, Vision.Tests/UnitTest1.cs -ErrorAction SilentlyContinue
Write-Host "Phase 0 OK. Copie maintenant les fichiers fournis par-dessus (ecraser App.xaml et App.xaml.cs), puis dotnet build."
