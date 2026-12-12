variable "subscription_id" {
  description = "Souscription Azure cible"
  type        = string
}

variable "project" {
  description = "Préfixe de toutes les ressources"
  type        = string
  default     = "houseflow"
}

variable "name" {
  description = "Nom de l'instance — prod (ou le nom de la preprod, #350)"
  type        = string

  validation {
    # Ce nom entre dans celui du serveur PostgreSQL (`psql-houseflow-<name>`),
    # qui est un label DNS public et globalement unique : 20 caractères au plus,
    # minuscules, chiffres et tirets, sans tiret en tête ni en queue.
    condition     = can(regex("^[a-z0-9]([a-z0-9-]{0,18}[a-z0-9])?$", var.name))
    error_message = "name doit être en minuscules, 1 à 20 caractères, sans tiret initial ni final."
  }
}

variable "location" {
  description = "Région Azure"
  type        = string
  default     = "westeurope"
}

variable "swa_location" {
  description = "Région de la Static Web App. Fixée à part de `location` : le service n'existe que dans westus2, centralus, eastus2, westeurope et eastasia (le contenu est servi par le CDN global, la région ne porte que l'API managée et les environnements de staging, inutilisés ici)"
  type        = string
  default     = "westeurope"
}

variable "expires_at" {
  description = "Échéance RFC3339 portée par le tag `ttl`, au-delà de laquelle un nettoyage par échéance détruit l'environnement. Vide = permanent (aucun tag ttl, donc hors de portée d'un tel nettoyage)"
  type        = string
  default     = ""

  validation {
    condition     = var.expires_at == "" || can(formatdate("YYYY-MM-DD", var.expires_at))
    error_message = "expires_at doit être vide ou un timestamp RFC3339 (ex. 2026-09-21T18:00:00Z)."
  }
}

variable "owner_run" {
  description = "Identifiant du run de `pipeline.yml` qui détient cette instance, porté par le tag `owner-run` (instances à échéance seulement). La preprod (#350) a un nom stable : ce tag dit quel run peut la déployer ou la détruire, pour qu'un run périmé ne détruise pas celle d'un run plus récent. Vide = pas de tag"
  type        = string
  default     = ""
}

# ── Réseau ───────────────────────────────────────────
# Chaque environnement a son propre VNet et aucun peering : deux instances
# peuvent donc porter le même plan d'adressage sans jamais se gêner. C'est ce
# qui permet de ne pas tenir de registre de plages par environnement.

variable "vnet_address_space" {
  description = "Espace d'adressage du VNet de l'environnement"
  type        = string
  default     = "10.0.0.0/16"
}

variable "db_subnet_prefix" {
  description = "Subnet délégué à PostgreSQL Flexible Server (/28 minimum)"
  type        = string
  default     = "10.0.0.0/28"
}

variable "cae_subnet_prefix" {
  description = "Subnet délégué au Container Apps Environment (/23 minimum en profil Consumption)"
  type        = string
  default     = "10.0.2.0/23"
}

# ── PostgreSQL ───────────────────────────────────────

variable "pg_version" {
  description = "Version majeure de PostgreSQL — c'est précisément ce qu'un environnement non permanent (preprod, #350) permet d'éprouver avant la prod"
  type        = string
  default     = "16"
}

variable "pg_sku" {
  description = "SKU du Flexible Server"
  type        = string
  default     = "B_Standard_B1ms"
}

variable "pg_storage_mb" {
  description = "Stockage du Flexible Server en Mo"
  type        = number
  default     = 32768
}

variable "pg_backup_retention_days" {
  description = "Rétention des sauvegardes"
  type        = number
  default     = 7
}

variable "entra_admin_object_id" {
  description = "Object ID de l'utilisateur administrateur Entra du serveur (accès psql via le bastion)"
  type        = string
}

variable "entra_admin_name" {
  description = "UPN de l'utilisateur administrateur Entra"
  type        = string
}

# ── Options par instance ─────────────────────────────

variable "bastion_enabled" {
  description = "Déploie le bastion SSH (tunnel vers PostgreSQL)"
  type        = bool
  default     = false
}

variable "bastion_ssh_public_key" {
  description = "Clé publique SSH autorisée sur le bastion"
  type        = string
  sensitive   = true
  default     = ""
}

variable "demo_mode" {
  description = "Active le mode démo de l'API (jeu de données de démonstration)"
  type        = bool
  default     = false
}

variable "posthog_logs_enabled" {
  description = "Exporte les journaux de l'API vers PostHog Logs (OTLP, #450), avec la clé de posthog_project_token. Activé par instances/prod.tfvars uniquement : toute autre instance (preprod, previews) n'exporte rien, par construction. La sortie console (Log Analytics) n'est jamais touchée."
  type        = bool
  default     = false
}

variable "posthog_project_token" {
  description = "Clé publique du projet PostHog (phc_..., #451 et #450) : l'API envoie ses événements d'usage MCP (anonymes, côté serveur) à PostHog EU et, si posthog_logs_enabled, ses journaux à PostHog Logs. Vide = rien n'est envoyé. Posée par le plan de la prod uniquement (pipeline.yml)."
  type        = string
  default     = ""

  validation {
    condition     = var.posthog_project_token == "" || startswith(var.posthog_project_token, "phc_")
    error_message = "posthog_project_token doit être la clé publique du projet PostHog (phc_...), ou vide."
  }
}

variable "preserved_emails" {
  description = "Comptes laissés intacts par la pseudonymisation du dump nocturne (instance permanente uniquement) : tous les autres sont remplacés avant que la donnée ne quitte la prod"
  type        = list(string)
  default     = []

  validation {
    # Passés au SQL de pseudonymisation dans un littéral : aucune apostrophe ne doit y entrer.
    condition     = alltrue([for e in var.preserved_emails : can(regex("^[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+$", e))])
    error_message = "preserved_emails ne doit contenir que des adresses e-mail simples."
  }
}

# ── Applications ─────────────────────────────────────

variable "image_tag" {
  description = "Tag des images applicatives"
  type        = string
  default     = "latest"
}

variable "ghcr_username" {
  description = "Compte GHCR utilisé pour tirer les images"
  type        = string
  default     = "barberouss"
}

variable "ghcr_pat" {
  description = "PAT GHCR (read:packages)"
  type        = string
  sensitive   = true
  default     = ""
}

variable "jwt_key" {
  description = "Clé de signature JWT de l'API"
  type        = string
  sensitive   = true
  default     = ""
}

# ── DNS ──────────────────────────────────────────────

variable "dns_zone" {
  description = "Zone DNS OVH"
  type        = string
  default     = "houseflow.cloud"
}

variable "frontend_host" {
  description = "Label du frontend sous la zone (www pour la prod). Vide = pas d'enregistrement"
  type        = string
  default     = ""
}

variable "api_host" {
  description = "Label de l'API sous la zone (api pour la prod). Vide = pas d'enregistrement"
  type        = string
  default     = ""
}

variable "apex_redirect" {
  description = <<-EOT
    Sert l'apex de la zone (houseflow.cloud) en HTTPS depuis la Container App de l'API, qui le
    redirige en 308 vers le frontend (#217). Prod seulement ; sans effet si `api_host` ou
    `frontend_host` est vide. La redirection web OVH de l'apex doit être supprimée à la main
    (espace client OVH, Domaines → Redirection) juste avant l'apply prod : l'enregistrement A posé ici
    ne peut pas coexister avec celui qu'elle gère (voir specs/architecture.md, « Redirection apex → www »).
  EOT
  type        = bool
  default     = false
}

# ── Ressources partagées, lues par nom fixe ──────────
# Le resource group et l'identité du certificat sont déduits de la
# permanence de l'instance (`local.shared_resource_group_name`,
# `local.certificate_identity_name` dans main.tf) : leur nom porte la
# souscription, donc aucune variable ne peut plus les figer identiques des
# deux côtés.

variable "key_vault_name" {
  description = "Nom du Key Vault portant le certificat wildcard. Le coffre vit dans la souscription de production ; son URI est dérivée de ce nom plutôt que lue par data source, pour qu'un environnement jetable n'ait aucun droit de plan de gestion sur cette souscription"
  type        = string
  default     = "kv-houseflow"

  validation {
    condition     = can(regex("^[a-zA-Z][a-zA-Z0-9-]{1,22}[a-zA-Z0-9]$", var.key_vault_name))
    error_message = "key_vault_name doit faire 3 à 24 caractères alphanumériques ou tirets, commencer par une lettre et ne pas finir par un tiret."
  }
}

variable "certificate_name" {
  description = "Nom du certificat wildcard, côté Key Vault comme côté environnement"
  type        = string
  default     = "wildcard-houseflow-cloud"
}

variable "dumps_storage_account_name" {
  description = "Storage account qui porte le conteneur db-dumps — celui des states de la souscription de production, quelle que soit la souscription de l'instance"
  type        = string
}
