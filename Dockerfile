FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:11.0 AS build
ARG TARGETARCH
WORKDIR /src
COPY src/ src/
RUN dotnet publish src/Umbraco.Commerce.DemoStore.Web -c Release -a "$TARGETARCH" --no-self-contained -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0
WORKDIR /app
COPY --from=build /publish/ ./
COPY --from=build --chown=app:app /src/src/Umbraco.Commerce.DemoStore.Web/wwwroot/media/ ./wwwroot/media/
RUN mkdir -p umbraco/Data umbraco/Logs /home/app/.aspnet/DataProtection-Keys \
    && chown -R app:app umbraco /home/app/.aspnet
USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "Umbraco.Commerce.DemoStore.Web.dll"]
