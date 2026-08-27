# Builds every module app (each already has its own production baseHref baked into its
# project.json - "/", "/emr/", "/billing/", etc.) and serves them all from one nginx, mirroring
# tools/dev-proxy.mjs's routing exactly so same-origin SSO (cookies + BroadcastChannel) works in
# production the same way it does locally against the proxy.
FROM node:24-alpine AS build
WORKDIR /src
COPY package.json package-lock.json ./
RUN npm ci
COPY . .
RUN npx nx run-many --target=build --all --configuration=production

FROM nginx:alpine AS runtime
COPY --from=build /src/dist/his-shell/browser /usr/share/nginx/html
COPY --from=build /src/dist/his-emr/browser /usr/share/nginx/html/emr
COPY --from=build /src/dist/his-billing/browser /usr/share/nginx/html/billing
COPY --from=build /src/dist/his-pharmacy/browser /usr/share/nginx/html/pharmacy
COPY --from=build /src/dist/his-lab/browser /usr/share/nginx/html/lab
COPY --from=build /src/dist/his-inventory/browser /usr/share/nginx/html/inventory
COPY --from=build /src/dist/his-hr/browser /usr/share/nginx/html/hr
COPY --from=build /src/dist/his-workflow/browser /usr/share/nginx/html/workflow
COPY nginx.conf /etc/nginx/conf.d/default.conf
EXPOSE 80
