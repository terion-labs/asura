# Debian 12 links the native helpers against glibc 2.36, below Asura's 2.38 floor.
FROM mirror.gcr.io/library/debian:bookworm-slim@sha256:e67eeead736ff7bbe258ef088bff683635c561b1fcfefad0806c1df4ab49ce0e AS desktop-build
RUN apt-get update && apt-get install -y --no-install-recommends build-essential ca-certificates curl file git python3 && rm -rf /var/lib/apt/lists/*
WORKDIR /build/asura-linux-payloads
COPY scripts/build-agent-desktop.sh scripts/
COPY licenses/native-desktop-automation-components.json licenses/
COPY native/agent-desktop/required-exports.txt native/agent-desktop/
ARG RID
RUN ./scripts/build-agent-desktop.sh --rid "$RID" && mv "native/artifacts/$RID/agent-desktop" /output

FROM scratch AS agent-desktop
COPY --from=desktop-build /output/ /

FROM mirror.gcr.io/library/debian:bookworm-slim@sha256:e67eeead736ff7bbe258ef088bff683635c561b1fcfefad0806c1df4ab49ce0e AS secret-build
RUN apt-get update && apt-get install -y --no-install-recommends libsecret-tools patchelf && rm -rf /var/lib/apt/lists/*
COPY scripts/stage-secret-tool.sh /stage-secret-tool.sh
RUN /stage-secret-tool.sh /output

FROM scratch AS secret-tool
COPY --from=secret-build /output/ /
