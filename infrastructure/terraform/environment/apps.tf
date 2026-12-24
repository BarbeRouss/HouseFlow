# ── Applications de l'environnement ──────────────────
#
# Chaque environnement porte ses applications : il n'existe plus d'environnement
# qui n'hébergerait que celles des autres. Les hôtes DNS vides désactivent le
# déploiement correspondant, ce qui sert aux essais d'infrastructure pure.

locals {
  api_image      = "ghcr.io/${lower(var.ghcr_username)}/${var.project}-api"
  frontend_fqdn  = var.frontend_host == "" ? null : "${var.frontend_host}.${var.dns_zone}"
  api_fqdn       = var.api_host == "" ? null : "${var.api_host}.${var.dns_zone}"
  api_app_name   = "ca-api-${var.name}"
  deploy_api     = var.api_host != ""
  deploy_web     = var.frontend_host != ""
  jwt_identifier = "HouseFlow-${var.name}"

  # L'apex est un second hostname de la Container App de l'API (#217) : il lui suffit d'un
  # enregistrement A et du TXT asuid, et le middleware ApexRedirect de l'API le renvoie vers le
  # frontend. Il faut donc les deux hôtes : sans frontend, il n'y a rien vers quoi rediriger.
  apex_redirect = var.apex_redirect && local.deploy_api && local.deploy_web
  apex_fqdn     = local.apex_redirect ? var.dns_zone : null

  # Émetteur OAuth et ressource MCP (issues #304, #305, #333), fixés en prod
  # seulement : ce sont des valeurs publiques, déduites de la permanence comme
  # `api_min_replicas`. Un environnement de PR ne les porte pas, donc ses
  # métadonnées annoncent son propre hôte (`api-pr-<n>`), déduit de la requête.
  oauth_env = local.is_permanent && local.deploy_api ? tomap({
    OAuth__Issuer       = "https://${local.api_fqdn}"
    OAuth__Resources__0 = "https://${local.api_fqdn}/mcp"
  }) : tomap({})
}

# ── API ──────────────────────────────────────────────

resource "azurerm_container_app" "api" {
  count = local.deploy_api ? 1 : 0

  name                         = local.api_app_name
  container_app_environment_id = azurerm_container_app_environment.env.id
  resource_group_name          = azurerm_resource_group.env.name
  revision_mode                = "Single"
  tags                         = local.tags

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.env.id]
  }

  registry {
    server               = "ghcr.io"
    username             = var.ghcr_username
    password_secret_name = "ghcr-pat"
  }

  secret {
    name  = "ghcr-pat"
    value = var.ghcr_pat
  }

  secret {
    name  = "db-connection"
    value = local.db_connection_string
  }

  secret {
    name  = "jwt-key"
    value = var.jwt_key
  }

  ingress {
    external_enabled = true
    target_port      = 8080
    transport        = "auto"

    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = local.api_min_replicas
    max_replicas = 1

    init_container {
      name   = "migrate"
      image  = "${local.api_image}:${var.image_tag}"
      cpu    = 0.25
      memory = "0.5Gi"
      args   = ["--migrate"]

      env {
        name        = "ConnectionStrings__houseflow"
        secret_name = "db-connection"
      }
      env {
        name  = "AZURE_CLIENT_ID"
        value = azurerm_user_assigned_identity.env.client_id
      }
    }

    container {
      name   = "api"
      image  = "${local.api_image}:${var.image_tag}"
      cpu    = 0.25
      memory = "0.5Gi"

      env {
        name        = "ConnectionStrings__houseflow"
        secret_name = "db-connection"
      }
      env {
        name        = "JWT__KEY"
        secret_name = "jwt-key"
      }
      env {
        name  = "Jwt__Issuer"
        value = local.jwt_identifier
      }
      env {
        name  = "Jwt__Audience"
        value = local.jwt_identifier
      }
      env {
        name  = "ASPNETCORE_ENVIRONMENT"
        value = local.is_permanent ? "Production" : "Staging"
      }
      env {
        name  = "AZURE_CLIENT_ID"
        value = azurerm_user_assigned_identity.env.client_id
      }
      dynamic "env" {
        for_each = local.oauth_env
        content {
          name  = env.key
          value = env.value
        }
      }
      # Frontend et API sont servis sous la même zone : le cookie de refresh
      # reste sur le SameSite=Lax par défaut.
      env {
        name  = "CORS__ORIGINS"
        value = "https://${local.frontend_fqdn}"
      }
      env {
        name  = "DEMO_MODE"
        value = tostring(var.demo_mode)
      }
      # Événements MCP vers PostHog (#451) : la clé publique du projet (phc_...) n'est posée que par le plan de la prod
      # (TF_VAR_posthog_project_token dans pipeline.yml). Vide ailleurs : pas de variable, l'API n'envoie rien.
      dynamic "env" {
        for_each = var.posthog_project_token != "" ? { ProjectToken = var.posthog_project_token } : {}
        content {
          name  = "PostHog__${env.key}"
          value = env.value
        }
      }
      # Journaux de l'API vers PostHog Logs (#450, sink OTLP de Serilog) : prod uniquement, avec la même clé publique
      # que ci-dessus. L'export n'existe que si PostHog__LogsEndpoint et la clé sont posés. Vider
      # PostHog__LogsEndpoint sur la Container App coupe l'export sans toucher au code (les événements MCP continuent) ;
      # la coupure durable est posthog_logs_enabled = false dans prod.tfvars. La sortie console, donc Log Analytics,
      # reste inchangée.
      dynamic "env" {
        for_each = var.posthog_logs_enabled && var.posthog_project_token != "" ? {
          LogsEndpoint = "https://eu.i.posthog.com/i/v1/logs"
          Environment  = var.name
        } : {}
        content {
          name  = "PostHog__${env.key}"
          value = env.value
        }
      }
      # Apex → www (#217) : l'API répond 308 vers le frontend aux requêtes adressées à l'apex.
      # Sans ces deux variables (tout sauf la prod), le middleware n'est pas enregistré.
      dynamic "env" {
        for_each = local.apex_redirect ? { Host = var.dns_zone, Target = "https://${local.frontend_fqdn}" } : {}
        content {
          name  = "ApexRedirect__${env.key}"
          value = env.value
        }
      }
      # Noms d'hôte acceptés par l'API (#542) : seul son FQDN public ; l'hôte par défaut *.azurecontainerapps.io
      # n'est pas accepté (personne ne l'utilise). Les sondes /alive et /health sont exemptées du filtrage (elles
      # envoient l'IP du pod en `Host`) : un hôte manquant donne des 400 visibles, jamais une boucle de redémarrage.
      dynamic "env" {
        for_each = local.api_fqdn != null ? { "0" = local.api_fqdn } : {}
        content {
          name  = "HttpEdge__AllowedHosts__${env.key}"
          value = env.value
        }
      }
      # /alive ne contrôle que le processus : une panne de Hangfire ou de la base ne redémarre jamais l'API (#595).
      # La purge nocturne est surveillée par /health/jobs (sonde externe).
      # Hangfire ne tourne qu'en prod (l'unique instance permanente) : ailleurs
      # il ne ferait que polir PostgreSQL en fond pour un job de nettoyage qui
      # n'a rien à nettoyer sur une base éphémère (issue #218).
      env {
        name  = "Hangfire__Enabled"
        value = tostring(local.is_permanent)
      }

      liveness_probe {
        transport = "HTTP"
        path      = "/alive"
        port      = 8080
      }

      startup_probe {
        transport = "HTTP"
        path      = "/alive"
        port      = 8080
      }
    }
  }
}

# ── Frontend ─────────────────────────────────────────
#
# Blazor WebAssembly est entièrement statique : aucun rendu côté serveur, donc
# aucun compute à payer. Une Static Web App en SKU Free coûte 0 $ là où une
# Container App maintenait un réplica en permanence. Le `wwwroot` compilé est
# téléversé par le pipeline avec le jeton de déploiement (`api_key`), et la
# Static Web App émet elle-même son certificat par délégation CNAME — elle ne
# consomme donc pas le wildcard.

resource "azurerm_static_web_app" "frontend" {
  count = local.deploy_web ? 1 : 0

  name                = "swa-${var.name}"
  resource_group_name = azurerm_resource_group.env.name
  location            = var.swa_location
  sku_tier            = "Free"
  sku_size            = "Free"
  tags                = local.tags
}

# ── Bastion ──────────────────────────────────────────
# Scale-to-zero Container App (Alpine + OpenSSH). Tunnel:
#
#   ssh -i <key> -L 5432:<pg_fqdn>:5432 bastion@<bastion_fqdn> -p 2222
#
# STOPPED BY DEFAULT (#384). The `Stopped` running state of Container Apps is not an
# attribute of this resource: Terraform does not see it (no drift), and a stopped app is
# neither billed nor woken up by an inbound connection, unlike scale-to-zero alone.
# Start, automatic stop after 1 h and the safety net live in
# `.github/workflows/bastion.yml` + `scripts/ci/bastion.sh`; `pipeline.yml` (job
# `bastion-stopped`) puts the app back to `Stopped` after every apply. `min_replicas = 0`
# is still useful DURING a session: the replica wakes up on the SSH connection. Procedure:
# docs/azure-setup-guide.md § 10.

resource "azurerm_container_app" "bastion" {
  count = var.bastion_enabled ? 1 : 0

  name                         = "ca-bastion-${var.name}"
  container_app_environment_id = azurerm_container_app_environment.env.id
  resource_group_name          = azurerm_resource_group.env.name
  revision_mode                = "Single"
  tags                         = local.tags

  ingress {
    external_enabled = true
    target_port      = 2222
    transport        = "tcp"
    exposed_port     = 2222

    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  secret {
    name  = "ssh-public-key"
    value = var.bastion_ssh_public_key
  }

  template {
    min_replicas = 0
    max_replicas = 1

    container {
      name   = "bastion"
      image  = "lscr.io/linuxserver/openssh-server:version-10.2_p1-r0"
      cpu    = 0.25
      memory = "0.5Gi"

      # Le DNS interne des Container Apps ne résout pas les zones privées, et
      # /etc/resolv.conf est monté par kubelet donc non modifiable durablement.
      # Contournement : résoudre le FQDN PostgreSQL via Azure DNS (168.63.129.16)
      # au démarrage et écrire le résultat dans /etc/hosts.
      command = ["/bin/sh", "-c"]
      args    = ["PG_IP=$(nslookup $PG_FQDN 168.63.129.16 2>/dev/null | grep -i 'address' | tail -1 | awk '{print $NF}'); if [ -n \"$PG_IP\" ] && [ \"$PG_IP\" != \"168.63.129.16\" ]; then echo \"$PG_IP $PG_FQDN\" >> /etc/hosts; echo \"Resolved $PG_FQDN -> $PG_IP\"; else echo \"WARNING: Could not resolve $PG_FQDN\"; fi; exec /init"]

      env {
        name  = "PG_FQDN"
        value = azurerm_postgresql_flexible_server.env.fqdn
      }
      env {
        name  = "PUID"
        value = "1000"
      }
      env {
        name  = "PGID"
        value = "1000"
      }
      env {
        name  = "TZ"
        value = "Europe/Brussels"
      }
      env {
        name  = "USER_NAME"
        value = "bastion"
      }
      env {
        name        = "PUBLIC_KEY"
        secret_name = "ssh-public-key"
      }
      env {
        name  = "DOCKER_MODS"
        value = "linuxserver/mods:openssh-server-ssh-tunnel"
      }
      env {
        name  = "LISTEN_PORT"
        value = "2222"
      }
    }
  }
}
