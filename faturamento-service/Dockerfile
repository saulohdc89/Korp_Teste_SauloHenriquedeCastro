# Estágio 1: build - contém o SDK completo do .NET
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build

WORKDIR /src/faturamento-service/Faturamento

# Copia o .proto mantendo a mesma estrutura relativa (../../proto/estoque.proto)
# que o .csproj espera quando compilado fora do Docker.
COPY proto/ /src/proto/

COPY faturamento-service/Faturamento/*.csproj ./
RUN dotnet restore

COPY faturamento-service/Faturamento/ ./
RUN dotnet publish -c Release -o /app/publish

# Estágio 2: imagem final - só o runtime do ASP.NET (bem mais leve que o SDK)
FROM mcr.microsoft.com/dotnet/aspnet:10.0

WORKDIR /app

COPY --from=build /app/publish .

EXPOSE 5063

ENV ASPNETCORE_URLS=http://+:5063

ENTRYPOINT ["dotnet", "Faturamento.dll"]