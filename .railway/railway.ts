import { defineRailway, github, project, service } from "railway/iac";
// This repository manages only its own resources in the environment. Other
// repositories export their own partial name.
// See https://docs.railway.com/infrastructure-as-code#multi-repo-projects
export const partial = "api";
export default defineRailway(() => {
  const api = service("api", {
    source: github("CesarReyes2023/comunibot"),
    build: { buildEnvironment: "V3", builder: "DOCKERFILE", dockerfilePath: "Dockerfile" },
    healthcheck: "/api/health/ready",
    healthcheckTimeout: 120,
    preDeploy: "dotnet Comunibot.Api.dll --migrate",
    replicas: { "sfo": 1 },
  });

  return project("comunibot", {
    variables: { managed: false },
    resources: [api],
  });
});
