# AGENT.md - Vision (reprise par une IA)
Voir le cahier des charges (source de verite). Regles : lire PROGRESS.md, une phase a la fois,
build + test avant de passer a la suivante, aucune logique metier dans les vues, moteur de scoring
en C# pur, code complet, identifiants en anglais, interface en francais, commentaires courts en francais,
un commit par phase sur dev (type(portee): description).
Commandes : dotnet build | dotnet test | dotnet run --project Vision.Desktop |
dotnet ef migrations add Nom --project Vision.Infrastructure --startup-project Vision.Desktop --output-dir Data/Migrations
