# 0003. The game server runs as one Cloud Run instance

- Status: accepted
- Date: 2026-12-22

## Context

The game server is one process that serves REST and long-lived WebSockets and keeps running matches in memory (ADR 0006). It needs a public `https`/`wss` endpoint, a PostgreSQL database and Firebase in the same Google Cloud project (`docs/ARCHITECTURE.md` §1.1).

The game is a demo. A few people play it at moments nobody can predict, and nobody operates it from day to day. The server therefore has to be reachable whenever someone opens the game and cost next to nothing while nobody does.

The earlier plan put an Orleans cluster on GKE Autopilot behind a load balancer, because silos must reach each other and the instances of a Cloud Run service cannot. ADR 0006 removed the cluster and that constraint with it.

## Decision

`Durak.Server` runs as a Cloud Run service.

- At most one instance, set as the service-level maximum, and a minimum of zero: an idle service has no instance and no compute cost.
- 1 vCPU. Below that, Cloud Run allows one concurrent request per instance, and every open WebSocket is a request.
- A request timeout of 3600 seconds, the maximum.
- Request-based billing. An instance with an open WebSocket counts as active: it has CPU and is billed.
- The service's `run.app` address, with the certificate Google manages for it, is the endpoint. There is no domain, load balancer or certificate to set up.
- PostgreSQL is Cloud SQL on the smallest shared-core tier. The edition is set to Enterprise explicitly: PostgreSQL 16 and later default to Enterprise Plus, which has no shared-core machines. The service reaches the database through the Cloud SQL connection that Cloud Run mounts as a Unix socket, with the password in Secret Manager.
- The service runs under its own service account, and GitHub Actions deploys through Workload Identity Federation. No service-account key exists.
- A `gcloud` script in the repository creates the resources. Terraform replaces it when there is a second environment to keep in step.

Cloud Run's documented behaviour sets four rules for the server:

| Cloud Run | The server |
|---|---|
| Closes a WebSocket after 60 minutes at most | Clients reconnect and resync from a snapshot as a normal path, not an error path (`docs/ARCHITECTURE.md` §5.6) |
| Stops an idle instance at any time, with SIGTERM and 10 seconds' notice | A stop is treated like a crash: a match is rebuilt from its command log (ADR 0005) |
| Can exceed the instance limit for a short time, and after a deploy the previous revision finishes the requests it already has | Two processes may run at once; the unique key of the command log keeps a match from running in both (ADR 0005) |
| Gives an instance no CPU while it serves no request | Nothing depends on a timer firing on time while nobody is connected: an overdue timer fires when the next connection arrives, and a match whose process was stopped waits for one of its players to return (ADR 0005) |

## Alternatives

**GKE Autopilot behind a Gateway (the earlier plan).** The place for a cluster of processes that talk to each other. For one process it adds a cluster, a load balancer with its own rules for the life of a WebSocket, a certificate that needs a domain, and a bill of tens of dollars a month whether or not anyone plays. It comes back with the scale-out step (`docs/ARCHITECTURE.md` §14).

**One Compute Engine VM with Docker Compose.** No cap on a connection's life, no instance replaced under the server, timers that always run: the closest to a classic game server. It runs, and is billed, around the clock, and it needs its own TLS, patching and deploy path.

**Cloud Run with several instances.** The instances of a service share no memory and cannot reach each other, and session affinity is best effort, so two players of one match could land on different instances. That needs the routing ADR 0006 left out.

**Cloud Run with a minimum of one instance.** The process and its timers stay alive with nobody connected, for the price of an always-on instance. The command log makes that unnecessary: a match is rebuilt when one of its players returns.

## Consequences

Easier:

- The game is reachable at any time and costs nothing for compute while nobody plays.
- There is no domain, certificate, load balancer, cluster or chart to maintain.
- A deploy is one command from CI, and a rollback is a traffic switch to the previous revision.
- A connected hour costs under ten cents at 1 vCPU and 0.5 GiB, inside a monthly free allowance of about 50 such hours. (List prices for us-central1, December 2026.)

Harder:

- The first player after a quiet period waits for an instance to start. In twelve such starts on 29 and 30 December 2026 the server listened after 3.3 to 5.2 seconds; signing in comes on top. The client waits for it on the loading screen (`docs/ARCHITECTURE.md` §4.2).
- The platform interrupts the server as a matter of course: every connection ends within the hour, and an instance can be replaced at any time. Reconnect and recovery are on the main path and have to be tested like one.
- After a deploy the previous revision keeps its open connections for up to an hour. Each process has its own matchmaker, so players still connected to the old one are matched only with each other until they reconnect.
- One instance takes at most 1,000 concurrent requests, so 1,000 connected players is the ceiling.
- The database is the fixed cost, about $10 a month, and it does not scale to zero. The shared-core tier has no SLA and allows about 25 connections, so the connection pool is capped.
