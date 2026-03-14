FROM debian:bookworm-slim

# Install minimal system dependencies
RUN apt-get update && apt-get install -y \
    curl \
    git \
    sudo \
    ca-certificates \
    zsh \
    iptables \
    nodejs \
    npm \
    gnupg \
    && useradd -m -s /usr/bin/zsh vscode \
    && echo "vscode ALL=(ALL) NOPASSWD:ALL" >> /etc/sudoers

# 1. Install .NET 8.0 SDK
RUN curl -sSL https://dot.net/v1/dotnet-install.sh | bash /dev/stdin --channel 8.0 --install-dir /usr/local/bin

# 2. Install MongoDB 7.0 (Community Edition)
RUN curl -fsSL https://www.mongodb.org/static/pgp/server-7.0.asc | \
    gpg --dearmor -o /usr/share/keyrings/mongodb-server-7.0.gpg \
    && echo "deb [ signed-by=/usr/share/keyrings/mongodb-server-7.0.gpg ] http://repo.mongodb.org/apt/debian bookworm/mongodb-org/7.0 main" \
    | tee /etc/apt/sources.list.d/mongodb-org-7.0.list \
    && apt-get update && apt-get install -y mongodb-org

RUN mkdir -p /data/db /var/log/mongodb \
    && chown -R vscode:vscode /data/db /var/log/mongodb

USER vscode
WORKDIR /home/vscode

# Set environment variables for .NET
ENV DOTNET_ROOT=/usr/local/bin
ENV PATH="${PATH}:${DOTNET_ROOT}:${DOTNET_ROOT}/tools"

WORKDIR /workspace