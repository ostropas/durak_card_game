#!/usr/bin/env bash
# Creates the Google Cloud resources of Durak.Server and applies their settings. Safe to run again.
# To use an account other than gcloud's active one: CLOUDSDK_CORE_ACCOUNT=<email> infra/setup-gcp.sh
set -euo pipefail

export CLOUDSDK_CORE_PROJECT=durak-cards-46509
export CLOUDSDK_CORE_DISABLE_PROMPTS=1
# gcloud's log files would keep the database password.
export CLOUDSDK_CORE_DISABLE_FILE_LOGGING=true

region=europe-west1
service=durak-server
images=durak
database_instance=durak
database=durak
database_user=durak
database_secret=durak-database
pool=github
provider=durak-card-game
github_repository_id=1505391352

runtime_account=$service@$CLOUDSDK_CORE_PROJECT.iam.gserviceaccount.com
deploy_account=github-deploy@$CLOUDSDK_CORE_PROJECT.iam.gserviceaccount.com

exists() { "$@" >/dev/null 2>&1; }

gcloud services enable \
  run.googleapis.com artifactregistry.googleapis.com sqladmin.googleapis.com secretmanager.googleapis.com \
  iam.googleapis.com iamcredentials.googleapis.com sts.googleapis.com

exists gcloud artifacts repositories describe "$images" --location="$region" ||
  gcloud artifacts repositories create "$images" --location="$region" --repository-format=docker

# A new account is not visible to every service at once.
exists gcloud iam service-accounts describe "$runtime_account" || {
  gcloud iam service-accounts create "$service" --display-name="Durak.Server on Cloud Run"
  sleep 60
}
exists gcloud iam service-accounts describe "$deploy_account" || {
  gcloud iam service-accounts create github-deploy --display-name="Deploys from GitHub Actions"
  sleep 60
}

# Storage never shrinks, so it does not grow by itself either.
exists gcloud sql instances describe "$database_instance" ||
  gcloud sql instances create "$database_instance" --region="$region" \
    --database-version=POSTGRES_18 --edition=enterprise --tier=db-f1-micro --availability-type=zonal \
    --storage-type=SSD --storage-size=10 --no-storage-auto-increase \
    --backup --backup-start-time=03:00 --deletion-protection
exists gcloud sql databases describe "$database" --instance="$database_instance" ||
  gcloud sql databases create "$database" --instance="$database_instance"
database_connection=$(gcloud sql instances describe "$database_instance" --format='value(connectionName)')

exists gcloud secrets describe "$database_secret" ||
  gcloud secrets create "$database_secret" --replication-policy=automatic
# The secret is where the password comes from: every run gives the user the password stored there.
stored_password=$(gcloud secrets versions list "$database_secret" --filter=state=ENABLED --limit=1 --format='value(name)')
if [[ -z $stored_password ]]; then
  password=$(openssl rand -hex 32)
  # Two revisions can run at once, and the instance takes about 25 connections.
  printf 'Host=/cloudsql/%s;Database=%s;Username=%s;Password=%s;Maximum Pool Size=10' \
    "$database_connection" "$database" "$database_user" "$password" |
    gcloud secrets versions add "$database_secret" --data-file=-
fi
password=$(gcloud secrets versions access latest --secret="$database_secret")
password=${password#*;Password=}
password=${password%%;*}
user_action=create
if exists gcloud sql users describe "$database_user" --instance="$database_instance"; then
  user_action=set-password
fi
gcloud sql users "$user_action" "$database_user" --instance="$database_instance" --password="$password"

# A Cloud SQL instance has no IAM policy of its own, so this role is granted on the project.
gcloud projects add-iam-policy-binding "$CLOUDSDK_CORE_PROJECT" --condition=None \
  --role=roles/cloudsql.client --member="serviceAccount:$runtime_account"
gcloud secrets add-iam-policy-binding "$database_secret" \
  --role=roles/secretmanager.secretAccessor --member="serviceAccount:$runtime_account"

# The first run starts from Google's sample image; GitHub Actions replaces it. Later runs keep the deployed one.
image=$(gcloud run services list --region="$region" --filter="metadata.name=$service" \
  --format='value(spec.template.spec.containers[0].image)')
image=${image:-us-docker.pkg.dev/cloudrun/container/hello}

# The reasons for these settings are in docs/adr/0003-cloud-run.md.
gcloud run deploy "$service" --region="$region" --image="$image" \
  --service-account="$runtime_account" --allow-unauthenticated \
  --min=0 --max=1 --cpu=1 --memory=512Mi --concurrency=1000 --timeout=3600 --cpu-throttling \
  --set-cloudsql-instances="$database_connection" \
  --set-secrets="ConnectionStrings__Durak=$database_secret:latest"

exists gcloud iam workload-identity-pools describe "$pool" --location=global ||
  gcloud iam workload-identity-pools create "$pool" --location=global
provider_action=create-oidc
if exists gcloud iam workload-identity-pools providers describe "$provider" --location=global --workload-identity-pool="$pool"; then
  provider_action=update-oidc
fi
gcloud iam workload-identity-pools providers "$provider_action" "$provider" --location=global --workload-identity-pool="$pool" \
  --issuer-uri=https://token.actions.githubusercontent.com \
  --attribute-mapping=google.subject=assertion.sub,attribute.repository_id=assertion.repository_id \
  --attribute-condition="assertion.repository_id == '$github_repository_id' && assertion.ref == 'refs/heads/main'"

pool_name=$(gcloud iam workload-identity-pools describe "$pool" --location=global --format='value(name)')
gcloud iam service-accounts add-iam-policy-binding "$deploy_account" --role=roles/iam.workloadIdentityUser \
  --member="principalSet://iam.googleapis.com/$pool_name/attribute.repository_id/$github_repository_id"

# What a deploy needs, each on its one resource and not on the project.
gcloud artifacts repositories add-iam-policy-binding "$images" --location="$region" \
  --role=roles/artifactregistry.writer --member="serviceAccount:$deploy_account"
gcloud run services add-iam-policy-binding "$service" --region="$region" \
  --role=roles/run.developer --member="serviceAccount:$deploy_account"
gcloud iam service-accounts add-iam-policy-binding "$runtime_account" \
  --role=roles/iam.serviceAccountUser --member="serviceAccount:$deploy_account"

gcloud run services describe "$service" --region="$region" --format='value(status.url)'
