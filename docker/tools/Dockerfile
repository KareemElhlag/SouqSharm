# .NET SDK for SouqSharm tooling (dotnet-ef, build, tests, format). Version = global.json (passed by the scripts).
ARG SDK_VERSION=11.0.100
FROM mcr.microsoft.com/dotnet/sdk:${SDK_VERSION}

ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 \
    NUGET_PACKAGES=/nuget/packages

COPY tools.sh /usr/local/bin/souq-tools
# Strip CR in case the file was checked out with CRLF on Windows.
RUN sed -i 's/\r$//' /usr/local/bin/souq-tools && chmod +x /usr/local/bin/souq-tools

WORKDIR /work
ENTRYPOINT ["souq-tools"]
CMD ["help"]
