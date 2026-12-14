# Deterministic Expo push stub for the relay benchmark. It is the harness itself (src/Test.Relay.Benchmark) running its
# "stub" command, so the stub and the checks that read it are one piece of code. Built by benchmarks/docker/compose.yaml
# from the repository root; expo-stub.Dockerfile.dockerignore limits the context to the harness.

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /repo
COPY src/Directory.Build.props src/
COPY src/Test.Relay.Benchmark/ src/Test.Relay.Benchmark/
RUN dotnet publish src/Test.Relay.Benchmark/Test.Relay.Benchmark.csproj -c Release -o /app -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
# curl backs the healthcheck.
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/ /app/
USER app
EXPOSE 8080
HEALTHCHECK --interval=2s --timeout=3s --retries=15 --start-period=10s CMD ["curl", "-fsS", "http://127.0.0.1:8080/stub/health"]
ENTRYPOINT ["dotnet", "/app/Wink.Relay.Benchmark.dll", "stub", "--listen", "http://+:8080/"]
