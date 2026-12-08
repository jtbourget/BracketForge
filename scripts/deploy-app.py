"""Deployment helper for Azure Container Apps (rg-wp1-f26-s01 compliant)."""
import json
import os
import subprocess
import sys
import tempfile
from pathlib import Path


def main():
    e = os.environ
    required = [
        "AZURE_SUBSCRIPTION_ID",
        "RESOURCE_GROUP",
        "CONTAINER_ENVIRONMENT",
        "CONTAINER_APP_NAME",
        "ACR_SERVER",
        "RUNTIME_IDENTITY_ID",
        "RUNTIME_CLIENT_ID",
        "PGHOST",
        "PGDATABASE",
        "PGUSER",
        "IMAGE_NAME",
    ]
    for key in required:
        if not e.get(key):
            raise SystemExit(f"Missing required environment variable: {key}")

    base = f"/subscriptions/{e['AZURE_SUBSCRIPTION_ID']}/resourceGroups/{e['RESOURCE_GROUP']}"
    app_name = e["CONTAINER_APP_NAME"]
    identity = e["RUNTIME_IDENTITY_ID"]
    location = e.get("AZURE_LOCATION", "eastus2")

    env = [
        {"name": "ASPNETCORE_HTTP_PORTS", "value": "8080"},
        {"name": "ASPNETCORE_ENVIRONMENT", "value": "Production"},
        {"name": "AZURE_CLIENT_ID", "value": e["RUNTIME_CLIENT_ID"]},
        {"name": "Database__Provider", "value": "PostgreSQL"},
        {"name": "PGHOST", "value": e["PGHOST"]},
        {"name": "PGPORT", "value": e.get("PGPORT", "5432")},
        {"name": "PGDATABASE", "value": e["PGDATABASE"]},
        {"name": "PGUSER", "value": e["PGUSER"]},
        {"name": "PGSSLMODE", "value": e.get("PGSSLMODE", "require")},
    ]

    doc = {
        "location": location,
        "identity": {
            "type": "UserAssigned",
            "userAssignedIdentities": {identity: {}},
        },
        "properties": {
            "environmentId": f"{base}/providers/Microsoft.App/managedEnvironments/{e['CONTAINER_ENVIRONMENT']}",
            "configuration": {
                "activeRevisionsMode": "Single",
                "maxInactiveRevisions": 10,
                "registries": [{"server": e["ACR_SERVER"], "identity": identity}],
                "ingress": {
                    "external": True,
                    "targetPort": 8080,
                    "transport": "auto",
                    "allowInsecure": False,
                },
            },
            "template": {
                "containers": [
                    {
                        "name": "bracketforge",
                        "image": e["IMAGE_NAME"],
                        "resources": {"cpu": 0.25, "memory": "0.5Gi"},
                        "env": env,
                    }
                ],
                "scale": {"minReplicas": 0, "maxReplicas": 1},
            },
        },
    }

    url = f"https://management.azure.com{base}/providers/Microsoft.App/containerApps/{app_name}?api-version=2025-07-01"

    with tempfile.TemporaryDirectory() as folder:
        path = Path(folder) / "app.json"
        path.write_text(json.dumps(doc))
        az_cmd = "az.cmd" if sys.platform == "win32" else "az"
        result = subprocess.run(
            [az_cmd, "rest", "--method", "PUT", "--url", url, "--body", "@" + str(path),
             "--only-show-errors", "--output", "none"],
            capture_output=True,
            text=True,
        )
        if result.returncode != 0:
            raise SystemExit(result.stderr)

    print(f"Deployment submitted for Container App {app_name}.")


if __name__ == "__main__":
    main()
