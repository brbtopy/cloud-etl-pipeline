Cloud-Native ETL Service — Context

Purpose
- Build a serverless, event-driven ETL pipeline in C#/.NET running on AWS Lambda to ingest, transform, and load data reliably, cost‑effectively, and with near‑real‑time responsiveness.

Objectives
- Automate ingestion from file drops and/or APIs.
- Enforce data contracts, validation, and idempotency.
- Provide observability (logs, metrics, traces) and robust error handling (retries, DLQs).
- Ship with CI/CD (GitHub Actions) and IaC (AWS CDK for .NET) for reproducible, fast deployments.

Non‑Goals (initially)
- Complex streaming (Kinesis/Kafka), advanced ML transformations, full-featured data catalog, UI dashboards.

Success Criteria / KPIs
- Latency: < 5 minutes from ingestion trigger to load completion for typical payloads.
- Reliability: > 99% successful runs; automatic retries and DLQ processing for the rest.
- Cost: Serverless pay‑per‑use with budget alarms and tagging.
- Quality: ≥ 80% unit test coverage on transformation and validation logic.
- Operability: Actionable metrics/alarms; MTTR < 30 minutes for common failures.

High‑Level Architecture
- Sources: S3 object drops (primary), optional HTTP/API pull (future), EventBridge schedules.
- Queueing: SQS between stages for buffering and decoupling.
- Compute: AWS Lambda functions in .NET 8 for ingest, transform, and load stages.
- Orchestration: Optionally AWS Step Functions for multi‑step workflows and retries.
- Storage/Targets: S3 data lake (bronze/silver/gold), optional Redshift or Athena for analytics.
- Idempotency: DynamoDB table to track processed items by deterministic keys.
- Secrets/Config: AWS Secrets Manager and Parameter Store.
- Observability: CloudWatch Logs, CloudWatch Metrics (EMF), AWS X‑Ray traces, CloudWatch Alarms + SNS notifications.

Data Flow (Typical S3 Ingestion)
1) Producer drops file to S3 `raw/` (bronze) bucket/prefix.
2) S3 Put trigger → Ingest Lambda validates metadata, computes idempotency key, and enqueues a job to SQS.
3) Transform Lambda (SQS consumer) reads source, validates schema, normalizes/cleans, and writes curated output to S3 `curated/` (silver).
4) Load Lambda is triggered (by S3 or SQS) to partition, optimize, and write final outputs to `analytics/` (gold) or load into Redshift.
5) Metrics and logs emitted at each stage; failures go through retries and then to DLQ with alerting.

Data Contracts & Schemas
- Maintain JSON Schemas in `schemas/` (versioned). Validate incoming payloads in Transform stage.
- Backward‑compatible changes follow SemVer. Breaking changes require migration notes.
- Record schema version alongside data artifacts and in metrics for traceability.

Idempotency & Exactly‑Once Semantics
- Compute deterministic keys from source identifiers (e.g., `bucket/key#etag` or business keys).
- Store processed keys in DynamoDB with TTL for windowed deduplication.
- Ensure S3 writes are safe via object versioning or overwrite rules; transformations are pure and repeatable.

Error Handling & Retries
- Lambda retries: enable with exponential backoff where appropriate.
- SQS redrive policies to DLQs; create a DLQ reprocessor Lambda with manual/automated replay.
- Emit structured error events to CloudWatch Logs and custom metrics; alert via CloudWatch Alarms → SNS.

Security & Compliance
- IAM least‑privilege policies per function.
- Encrypt at rest (S3 SSE‑KMS, DynamoDB, Secrets Manager) and in transit (TLS).
- Optionally place Lambdas in a VPC for private endpoints; use VPC endpoints for S3/DynamoDB when needed.
- Audit via AWS CloudTrail; tag resources for ownership/cost.

Cost Management
- Apply mandatory tags: `Project`, `Env`, `Owner`, `CostCenter`.
- Set AWS Budgets with alert thresholds; monitor Lambda/SQS/S3 costs.
- Prefer batching and compression where appropriate to reduce invocations and storage.

Environments
- `dev` (rapid iteration), `staging` (pre‑prod validation), `prod` (hardened). Separate accounts preferred; otherwise prefixes and isolated stacks.
- Per‑env config via Parameter Store/Secrets Manager; never hard‑code secrets.

Infrastructure as Code (AWS CDK for .NET)
- Tech: AWS CDK (C#) targeting .NET 8. Stacks per env: `IngestionStack`, `TransformStack`, `LoadStack`, `ObservabilityStack`.
- CDK resources: S3 buckets (bronze/silver/gold), SQS queues + DLQs, Lambdas, DynamoDB idempotency table, CloudWatch alarms/dashboards, optional Step Functions state machine.
- Bootstrap once per account/region: `cdk bootstrap`.
- Synthesize and deploy: `cdk synth`, `cdk deploy --all`.

Repository Structure
- `src/`
  - `Functions/`
    - `IngestFunction/`
    - `TransformFunction/`
    - `LoadFunction/`
    - `Shared/` (common models, schema validation, logging/metrics helpers)
- `infrastructure/` (CDK app and stacks in C#)
- `schemas/` (JSON Schemas and examples)
- `tests/` (xUnit projects mirroring functions and shared lib)
- `.github/workflows/` (CI/CD pipelines)
- `docs/` (design notes, runbooks)
- `CONTEXT.md` (this file)

Local Development
- Prerequisites: .NET 8 SDK, AWS CLI v2 (configured), Node.js (for CDK toolchain), Docker (optional for local testing), AWS SAM CLI or AWS Toolkit for .NET (optional).
- Build & test: `dotnet build`, `dotnet test`.
- Lambda local: `sam local invoke` (template) or `dotnet lambda` tooling; use sample events in `tests/fixtures/`.
- Lint/format: follow standard .NET formatting; enforce via CI.

CI/CD (GitHub Actions)
- Pull Requests: restore cache, build, run `dotnet test`, static checks, upload coverage.
- Main branch: build/test → `cdk synth` → deploy to `dev` (auto); gated promotion to `staging`/`prod` via approvals.
- Secrets: GitHub OIDC to AWS or repository secrets for federated deploy; no static keys.
- Artifacts: store CDK synth output and test reports.

Testing Strategy
- Unit tests (xUnit + Moq) for transformation and validation logic.
- Contract tests validate sample payloads against JSON Schemas.
- Integration tests (optional) using LocalStack or ephemeral AWS stacks in `dev`.
- Smoke tests post‑deploy (canary Lambda or simple end‑to‑end check via Step Functions).

Observability
- Structured logging (JSON) with correlation IDs and event keys.
- Metrics via CloudWatch Embedded Metric Format (counts, durations, error rates, DQ failures).
- Tracing with AWS X‑Ray (enabled on all Lambdas and downstream calls).
- Dashboards and alarms for SLOs: latency, error rate, DLQ depth, throttles.

Step‑by‑Step Build Plan (Milestones)

CURRENT STATUS (as of 2025-10-16):
✅ Milestones 1-4 COMPLETE - Core ETL pipeline operational
📍 NEXT: Milestone 5 - Idempotency & Data Quality

---

1) Repo bootstrap ✅ COMPLETE
   - Initialize solution, projects, and CDK app; commit skeleton.
   - Acceptance: `dotnet build` and `cdk synth` succeed; empty stacks deploy.
   - Status: All Lambda functions build successfully with proper runtime config

2) Ingest stage ✅ COMPLETE
   - Create S3 raw bucket and S3→Lambda trigger; implement `IngestFunction` to validate events and enqueue SQS.
   - Acceptance: dropping a test file emits an SQS message; metrics/logs present.
   - Status: S3 trigger working, messages sent to Transform queue with idempotency keys

3) Transform stage ✅ COMPLETE
   - Create SQS queue (with DLQ) and `TransformFunction` to validate against JSON Schema and write curated S3 output.
   - Acceptance: message consumed, file written to `curated/`, schema violations go to DLQ with alarms.
   - Status: SQS consumer working, files written to curated bucket with date partitioning
   - Note: Full JSON schema validation pending (Milestone 5)

4) Load stage ✅ COMPLETE
   - Implement `LoadFunction` to partition/optimize (e.g., Parquet) and write to `analytics/` or load to Redshift.
   - Acceptance: curated input produces partitioned analytics output; basic queryable table exists.
   - Status: Date-partitioned output to analytics bucket working (YYYY/MM/DD structure)
   - Note: Parquet conversion optional for future enhancement

5) Idempotency & DQ 📍 NEXT MILESTONE
   - Add DynamoDB idempotency table and enforce deduplication across stages.
   - Add data quality checks (nulls, ranges, referential) with metrics.
   - Acceptance: replays don't duplicate outputs; DQ failures are visible and alerted.
   
   Implementation Tasks:
   a) Create DynamoDB table with IdempotencyKey (PK), ProcessedAt (timestamp), TTL
   b) Update Transform/Load Lambdas to check DynamoDB before processing
   c) Implement JSON Schema validation using schemas/ directory
   d) Add DQ metrics emission to CloudWatch
   e) Configure SQS DLQ redrive policy (max 3 retries)
   f) Create DLQ reprocessor Lambda

6) Observability & Alarms
   - Add EMF metrics, X‑Ray, dashboards, and alarms (error rate, DLQ depth, processing latency).
   - Acceptance: dashboards render; synthetic alarm triggers SNS.
   - Status: Basic CloudWatch logging operational; EMF and X-Ray pending

7) CI/CD
   - Implement GitHub Actions for PR and main with OIDC to AWS; deploy `dev` on merge; manual promotion gates.
   - Acceptance: pipeline runs green; one‑click deploy to `staging`.
   - Status: Manual deployment working via `cdk deploy`

8) Cost & Hardening
   - Add budgets, tagging, concurrency limits, and S3 lifecycle rules; review IAM least privilege.
   - Acceptance: budgets/alerts configured; access analyzer clean; lifecycle rules active.
   - Status: Basic IAM roles configured; tagging and budgets pending

Operational Runbooks
- DLQ replay: filter by time/key, invoke reprocessor with batch size and backoff.
- Backfill: run Step Functions with date range to reprocess historical data safely.
- On‑call: triage flow, log/metric queries, rollback guidance.

Risks & Decisions Log
- Choose CDK vs Terraform (selected CDK for .NET to align with language and speed).
- Schema evolution policy and migration strategy.
- Storage format selection (CSV → Parquet) and partitioning scheme.

Glossary
- Bronze/Silver/Gold: raw/curated/analytics data zones.
- DLQ: Dead‑Letter Queue used for failed messages.
- EMF: Embedded Metric Format for structured metrics in logs.

