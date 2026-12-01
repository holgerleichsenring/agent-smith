using AgentSmith.Application.Services.Pocs.GitOps;

namespace AgentSmith.Tests.Pocs.GitOps;

/// <summary>2026-12-01-ebf3c: the six-file Ingress/NetworkPolicy template Install wrote before the Gateway API starter,
/// filled as it was for the sound target — the template already installed on many targets, and the one the render and
/// commit tests exercise (an Ingress 'app', a NetworkPolicy, a ResourceQuota).</summary>
internal static class PocLegacyTemplate
{
    public static IReadOnlyList<PocTemplateFile> Files { get; } =
    [
        new("namespace.yaml", """
# agent-smith: poc app template of target main, written once by poc-target-install; yours to edit
apiVersion: v1
kind: Namespace
metadata:
  name: "{namespace}"
  labels:
    agent-smith.io/poc: "{app}"
"""),
        new("resourcequota.yaml", """
# agent-smith: poc app template of target main, written once by poc-target-install; yours to edit
apiVersion: v1
kind: ResourceQuota
metadata:
  name: app
  namespace: "{namespace}"
spec:
  hard:
    limits.cpu: "1"
    limits.memory: "1Gi"
    limits.ephemeral-storage: "2Gi"
    pods: "4"
"""),
        new("deployment.yaml", """
# agent-smith: poc app template of target main, written once by poc-target-install; yours to edit
# codeably sets replicas, the image (by digest), the readiness probe, envFrom, the proxy variables, the pod
# labels, the sync wave and the variables checksum at every commit.
apiVersion: apps/v1
kind: Deployment
metadata:
  name: app
  namespace: "{namespace}"
  labels:
    app.kubernetes.io/name: app
    agent-smith.io/poc: "{app}"
spec:
  replicas: 1
  progressDeadlineSeconds: 600
  strategy:
    type: RollingUpdate
    rollingUpdate:
      maxUnavailable: 0
      maxSurge: 1
  selector:
    matchLabels:
      app.kubernetes.io/name: app
      agent-smith.io/poc: "{app}"
  template:
    metadata:
      labels:
        app.kubernetes.io/name: app
        agent-smith.io/poc: "{app}"
    spec:
      automountServiceAccountToken: false
      securityContext:
        runAsNonRoot: true
        runAsUser: 10001
        runAsGroup: 10001
        fsGroup: 10001
        seccompProfile:
          type: RuntimeDefault
      containers:
        - name: app
          ports:
            - name: http
              containerPort: {port}
          securityContext:
            runAsNonRoot: true
            runAsUser: 10001
            readOnlyRootFilesystem: true
            allowPrivilegeEscalation: false
            capabilities:
              drop: ["ALL"]
          resources:
            requests:
              cpu: "50m"
              memory: "128Mi"
            limits:
              cpu: "500m"
              memory: "512Mi"
              ephemeral-storage: "256Mi"
          volumeMounts:
            - name: tmp
              mountPath: /tmp
      volumes:
        - name: tmp
          emptyDir:
            sizeLimit: 64Mi
"""),
        new("service.yaml", """
# agent-smith: poc app template of target main, written once by poc-target-install; yours to edit
apiVersion: v1
kind: Service
metadata:
  name: app
  namespace: "{namespace}"
spec:
  selector:
    app.kubernetes.io/name: app
    agent-smith.io/poc: "{app}"
  ports:
    - name: http
      port: 80
      targetPort: {port}
"""),
        new("ingress.yaml", """
# agent-smith: poc app template of target main, written once by poc-target-install; yours to edit
# codeably sets the ingress class, the host, the auth annotations and (with ingress.tls_issuer) TLS at every commit.
apiVersion: networking.k8s.io/v1
kind: Ingress
metadata:
  name: app
  namespace: "{namespace}"
spec:
  rules:
    - host: "{host}"
      http:
        paths:
          - path: /
            pathType: Prefix
            backend:
              service:
                name: app
                port:
                  number: 80
"""),
        new("networkpolicy.yaml", """
# agent-smith: poc app template of target main, written once by poc-target-install; yours to edit
# Ingress only from the ingress controller; egress only to the cluster DNS and the egress proxy.
apiVersion: networking.k8s.io/v1
kind: NetworkPolicy
metadata:
  name: app
  namespace: "{namespace}"
spec:
  podSelector:
    matchLabels:
      app.kubernetes.io/name: app
      agent-smith.io/poc: "{app}"
  policyTypes:
    - Ingress
    - Egress
  ingress:
    - from:
        - namespaceSelector:
            matchLabels:
              kubernetes.io/metadata.name: "ingress-nginx"
      ports:
        - protocol: TCP
          port: {port}
  egress:
    - to:
        - namespaceSelector:
            matchLabels:
              kubernetes.io/metadata.name: "kube-system"
          podSelector:
            matchLabels: {"k8s-app": "kube-dns"}
      ports:
        - protocol: UDP
          port: 53
        - protocol: TCP
          port: 53
    - to:
        - namespaceSelector:
            matchLabels:
              kubernetes.io/metadata.name: "egress"
          podSelector:
            matchLabels: {"app": "egress-proxy"}
      ports:
        - protocol: TCP
          port: 3128
"""),
    ];
}
