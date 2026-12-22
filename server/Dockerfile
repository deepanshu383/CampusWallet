FROM node:24-bookworm-slim
WORKDIR /srv/wallet
COPY package.json package-lock.json ./
RUN npm ci --omit=dev --ignore-scripts --no-audit --no-fund
COPY server.mjs api.mjs wallet.mjs ./
ENV NODE_ENV=production HOST=0.0.0.0 PORT=5088
USER node
EXPOSE 5088
CMD ["node", "server.mjs"]
