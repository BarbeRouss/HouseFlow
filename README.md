# HouseFlow

Application de suivi de maintenance pour la maison. Backend .NET 11 + Frontend Blazor WebAssembly (UI Tailwind sur mesure, icônes Lucide de Blazor Blueprint), orchestré par Aspire.

## Quick Start

```bash
# Prérequis: .NET 11 SDK, Node.js 20+ (Node uniquement pour la CSS Tailwind + Playwright)

# Lancement (PostgreSQL + API + Frontend) ; le build compile aussi la CSS Tailwind
dotnet run --project src/HouseFlow.AppHost
```

**Accès:**
| Service | URL |
|---------|-----|
| Frontend | http://localhost:3000 |
| API | http://localhost:5203 |
| Doc API | http://localhost:3000/developers/api (contrat : `specs/openapi.yaml`) |
| Aspire Dashboard | http://localhost:15000 |

**Utilisateur par défaut** (dev uniquement):
- Email: `admin@admin.com`
- Password: `admin`

**Alternative : Dev Container** — pour développer sans installer .NET/Node localement et éviter les conflits de ports entre sessions parallèles, voir [`.devcontainer/README.md`](.devcontainer/README.md).

## Tests et commandes

`dotnet test` lance les tests unitaires et d'intégration, `bash scripts/verify-e2e.sh` les tests E2E Playwright.
Checklist avant push : [`CLAUDE.md`](CLAUDE.md). Ports des worktrees en parallèle, pièges du devcontainer : section *Testing* de [`PROJECT_KNOWLEDGE.md`](PROJECT_KNOWLEDGE.md#testing).

## RGPD / Protection des données

- Droits des utilisateurs dans l'application : Paramètres → **Profil** (rectification), **Mes données** (export JSON/CSV), **Supprimer mon compte** (effacement). Pages `/privacy` et `/terms` (FR/EN).
- Dossier de conformité (registre Art. 30, rétention, sous-traitants, procédure de violation) : [`docs/gdpr/`](docs/gdpr/README.md) et [`docs/security/`](docs/security/breach-notification-procedure.md).
- Purge automatique : job Hangfire `data-retention` (quotidien, section `DataRetention` de `appsettings.json`). Kill-switch en cas d'incident : `dotnet HouseFlow.API.dll --revoke-all-sessions`.

## Dépannage

### Port 22222 occupé (Aspire)
```bash
# Windows
netstat -ano | findstr :22222
taskkill /PID <PID> /F

# Linux/Mac
lsof -ti:22222 | xargs kill -9
```

### Build frontend échoue
```bash
cd src/HouseFlow.Web
rm -rf node_modules bin obj
dotnet build
```

## Documentation

| Sujet | Document |
|-------|----------|
| Architecture, structure du code, workflow API-first, base de données, lancement et tests en détail | [`PROJECT_KNOWLEDGE.md`](PROJECT_KNOWLEDGE.md) |
| Règles de travail, checklist avant push, RGPD, gestion des issues | [`CLAUDE.md`](CLAUDE.md) |
| Circuit des agents (`status:*`, `hf-state`) | [`docs/architecture/hf-dispatch-states.md`](docs/architecture/hf-dispatch-states.md) |
| Produit, contrat d'API (`specs/openapi.yaml`), maquettes | [`specs/`](specs/) |
| Dev Container | [`.devcontainer/README.md`](.devcontainer/README.md) |
