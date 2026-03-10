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
    && useradd -m -s /usr/bin/zsh vscode \
    && echo "vscode ALL=(ALL) NOPASSWD:ALL" >> /etc/sudoers

USER vscode
WORKDIR /home/vscode

WORKDIR /workspace