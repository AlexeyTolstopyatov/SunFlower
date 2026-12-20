# CoffeeLake (c) 2026
# Procude toxic waste right now

dotnet publish -c Release -r win-x64 --self-contained true
dotnet publish -c Release -r linux-x64 --self-contained true
dotnet publish -c Release -r linux-musl-x64 --self-contained true
