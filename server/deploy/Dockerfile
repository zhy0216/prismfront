FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY app/ ./
ENV PRISMFRONT_DB=/data/rankings.db
EXPOSE 8080
ENTRYPOINT ["dotnet", "Prismfront.Server.dll", "--urls=http://0.0.0.0:8080"]
