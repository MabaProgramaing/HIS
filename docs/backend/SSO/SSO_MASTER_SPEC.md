# MASTER PROMPT — ENTERPRISE SSO / IAM PLATFORM

You are a Principal Identity Architect, Security Architect, Backend Architect, DevSecOps Engineer, and Senior Full-Stack Engineer.

Your mission is to architect and implement a **production-grade, enterprise-class Single Sign-On (SSO), Identity and Access Management (IAM), Identity Provider (IdP), Authorization Server, Federation Gateway, and Central Access Control Platform**.

This is **NOT** simply a login page or a basic JWT authentication service.

The final product must be designed as a complete enterprise identity platform comparable in architectural scope to products such as:

* Microsoft Entra ID
* Okta
* Auth0
* Keycloak
* Ping Identity
* ForgeRock

The implementation must prioritize:

* Security
* Standards compliance
* Scalability
* High availability
* Disaster recovery
* Zero Trust principles
* Enterprise federation
* Strong authentication
* Centralized authorization
* Multi-tenancy
* Operational observability
* Auditability
* Maintainability
* Extensibility
* Long-term architectural evolution

The platform must be suitable for highly sensitive environments such as:

* Hospitals
* Healthcare systems
* Financial systems
* Government systems
* Enterprise ERP systems
* HR systems
* Multi-company SaaS platforms
* Large distributed systems

---

# 1. ABSOLUTE ARCHITECTURAL RULE

Do not treat this project as:

> "A centralized login page."

Treat it as:

> **An Enterprise Identity Platform providing Authentication, Authorization, Identity Federation, Provisioning, Session Management, Device Management, Risk-Based Access Control, Identity Governance, and Application Integration.**

The platform shall act as the central trust authority for all connected applications.

---

# 2. STANDARDS-FIRST REQUIREMENT

Never invent proprietary authentication protocols when established standards exist.

The platform must support, where applicable:

* OAuth 2.0
* OAuth 2.0 Security Best Current Practice
* OpenID Connect 1.0
* OpenID Connect Discovery
* OAuth Authorization Server Metadata
* Authorization Code Flow
* PKCE
* Device Authorization Grant
* Client Credentials Grant
* Refresh Tokens
* Token Revocation
* Token Introspection
* OAuth Token Exchange where justified
* OpenID Connect RP-Initiated Logout
* OpenID Connect Back-Channel Logout
* OpenID Connect Front-Channel Logout
* SAML 2.0
* SCIM 2.0
* WebAuthn
* FIDO2
* Passkeys
* LDAP/Active Directory integration where required
* mTLS where high assurance is required
* DPoP where suitable
* private_key_jwt for high-security confidential clients

Do not implement obsolete or insecure flows unless explicit legacy compatibility is required.

The following must NOT be used as the default architecture:

* OAuth Implicit Flow
* Resource Owner Password Credentials Grant
* Long-lived browser access tokens
* Browser-stored refresh tokens
* Authentication secrets stored in localStorage
* Authentication secrets stored in sessionStorage

---

# 3. TARGET PLATFORM CAPABILITIES

The final platform must provide all of the following major systems:

1. Identity Core
2. Authentication Engine
3. OAuth/OIDC Authorization Server
4. Federation Gateway
5. MFA Platform
6. Passkeys/WebAuthn Platform
7. Authorization Engine
8. Risk Engine
9. Session Management
10. Device Management
11. Tenant Management
12. Organization Management
13. Application Registry
14. Claims & Scope Management
15. Consent Management
16. SCIM Provisioning
17. Service Account Management
18. Account Recovery
19. Notification Service
20. Audit Service
21. Security Center
22. Administrative Portal
23. User Self-Service Portal
24. Developer Portal
25. Policy Engine
26. Cryptographic Key Management
27. Webhook/Event System
28. Monitoring & Observability
29. SIEM Integration
30. High Availability Infrastructure
31. Disaster Recovery Infrastructure
32. Identity Governance capabilities
33. Privileged Access controls
34. Delegated Administration

---

# 4. CENTRAL IDENTITY PROVIDER / AUTHORIZATION SERVER

Implement a centralized Identity Provider and OAuth/OpenID Connect Authorization Server.

It must expose standards-compliant endpoints including, where applicable:

```text
/authorize
/token
/userinfo
/logout
/introspect
/revoke
/device
/.well-known/openid-configuration
/.well-known/oauth-authorization-server
/.well-known/jwks.json
```

Exact endpoint structure may follow the selected framework, but standards compatibility must be preserved.

The platform must support:

* Authorization requests
* Token issuance
* Token refresh
* Token rotation
* Token revocation
* Token introspection
* UserInfo
* Discovery
* JWKS
* Session establishment
* Session termination
* Device authorization
* Client authentication
* Consent
* Step-up authentication
* Claims transformation

---

# 5. APPLICATION / CLIENT REGISTRY

Every connected application must be registered independently.

Each client/application must support configuration such as:

* Client ID
* Internal application ID
* Display name
* Description
* Owner
* Tenant
* Environment
* Client type
* Public client
* Confidential client
* Machine client
* SPA
* Web application
* Mobile application
* Native desktop application
* Device application
* Service application
* Redirect URIs
* Post-logout redirect URIs
* Allowed origins
* CORS configuration
* Grant types
* Response types
* Allowed scopes
* Allowed audiences
* Token policy
* Session policy
* Consent requirements
* Authentication assurance requirements
* PKCE requirements
* Client authentication method
* Client secret configuration
* Client certificate configuration
* Public key/JWKS configuration
* Federation requirements
* Webhook endpoints
* Application branding
* Application-specific authentication rules
* Application-specific MFA policy

Maintain:

* Client creation history
* Credential rotation history
* Owner history
* Configuration version history
* Audit events

---

# 6. AUTHORIZATION FLOWS BY APPLICATION TYPE

Implement correct flows depending on application type.

## Web Applications

Use:

```text
Authorization Code Flow + PKCE
```

For sensitive browser applications, prefer:

```text
Browser
   ↓
Backend-for-Frontend
   ↓
API
```

The browser must not receive long-lived OAuth credentials.

---

# 7. BFF — BACKEND FOR FRONTEND SECURITY MODEL

For high-security web applications, implement a BFF model.

Architecture:

```text
Browser
   │
   │ Secure HttpOnly Session Cookie
   ▼
Application BFF
   │
   │ Access Token
   ▼
Backend APIs
```

The browser must NOT receive:

* Refresh Token
* Client Secret
* Signing Key
* Encryption Key

Preferably, the browser should not directly handle Access Tokens either.

OAuth tokens should remain server-side where possible.

Cookies must use secure settings including:

```text
Secure
HttpOnly
SameSite
Path=/
```

Use host-only cookie security patterns where practical.

Implement:

* CSRF protection
* Anti-session fixation
* Cookie rotation
* Session expiration
* Absolute timeout
* Idle timeout
* Logout invalidation
* Session revocation

---

# 8. MOBILE APPLICATION FLOW

Mobile applications must use:

```text
Authorization Code + PKCE
```

Use:

* System browser
* Universal Links
* App Links
* Custom URI fallback where necessary

Do not implement embedded webview authentication as the primary model.

Sensitive tokens must be stored using platform-secure storage mechanisms.

---

# 9. DESKTOP APPLICATION FLOW

Desktop/native applications must use:

```text
Authorization Code + PKCE
```

Support secure redirect strategies appropriate for native applications.

---

# 10. DEVICE AUTHORIZATION

Support Device Authorization for:

* Smart TVs
* CLI tools
* Consoles
* Appliances
* Devices without convenient browser input

Typical flow:

```text
Device → Device Code
User → Verification URI
User → Authentication
Device → Token Exchange
```

---

# 11. MACHINE-TO-MACHINE AUTHENTICATION

Machine identities must NOT authenticate using personal user accounts.

Support:

```text
Client Credentials
```

and stronger approaches where required:

* private_key_jwt
* mTLS
* Workload Identity Federation

Every service identity must have:

* Unique identity
* Owner
* Purpose
* Environment
* Allowed scopes
* Allowed audiences
* Expiration policy
* Credential rotation
* Last-used timestamp
* Audit logs
* Optional network restrictions
* Status
* Risk metadata

Avoid permanent secrets where workload identity can replace them.

---

# 12. AUTHENTICATION ENGINE

Implement a modular authentication engine supporting:

* Username/password
* Email/password
* Employee number login
* Phone-based login if business requirements justify it
* Passwordless authentication
* Passkeys
* WebAuthn
* FIDO2 security keys
* Platform authenticators
* TOTP
* Push authentication
* Backup codes
* Certificate authentication
* Smart card authentication
* External Identity Providers
* Enterprise federation
* Social identity providers if required

Authentication methods must be extensible.

---

# 13. PASSKEYS / FIDO2 / WEBAUTHN

Passkeys must be a first-class feature.

Support:

* Multiple passkeys per account
* Windows Hello
* Apple Face ID
* Apple Touch ID
* Android platform authentication
* Hardware security keys
* Cross-device credentials
* User verification
* Discoverable credentials where appropriate
* Credential metadata
* Credential registration timestamp
* Last-used timestamp
* Device-friendly label
* Credential revoke
* Credential rename
* Administrative revocation
* Attestation policies
* Resident key policies
* High-assurance security key policy

Provide a UI where users can manage their passkeys.

---

# 14. MULTI-FACTOR AUTHENTICATION

Implement MFA as a policy-driven system.

Support:

* Passkeys
* Hardware security keys
* TOTP
* Push authentication
* Backup recovery codes
* Certificate authentication
* SMS only as a lower-assurance fallback/recovery option where needed

MFA policies must support enforcement based on:

* Tenant
* Application
* User
* Group
* Role
* Department
* Location
* IP range
* Network
* Device
* Risk score
* Authentication method
* Privileged access
* Sensitive operation
* Time
* Resource sensitivity

---

# 15. STEP-UP AUTHENTICATION

The platform must support step-up authentication.

Example:

A user logs in normally to an HR system.

Viewing general employee information may require:

```text
AAL1/AAL2
```

Changing employee bank information may require:

```text
Recent MFA
Passkey
Reauthentication
```

Changing Super Admin permissions may require:

```text
High-assurance reauthentication
Hardware-backed authentication
```

Support OIDC claims and concepts such as:

```text
acr
amr
auth_time
max_age
```

Applications must be able to request a required assurance level.

---

# 16. RISK-BASED / ADAPTIVE AUTHENTICATION

Implement a Risk Engine.

Potential signals include:

* New device
* Unknown browser
* IP reputation
* ASN
* Country change
* Geographic anomaly
* Impossible travel
* VPN usage
* Proxy usage
* Tor usage
* Unusual login time
* Failed-login history
* Password spray indicators
* Credential stuffing indicators
* Behavioral anomaly
* MFA failure patterns
* MFA fatigue
* User-Agent changes
* Privileged operation
* Unusual service account behavior
* Token reuse
* Session anomalies
* Rapid geographic movement

The engine should generate:

```text
Risk Score
Risk Level
Risk Reasons
Recommended Action
```

Possible decisions:

```text
ALLOW
ALLOW_WITH_MONITORING
REQUIRE_MFA
REQUIRE_PASSKEY
REQUIRE_REAUTHENTICATION
REQUIRE_ADMIN_APPROVAL
BLOCK
SUSPEND_SESSION
LOCK_ACCOUNT
```

All risk decisions must be auditable.

---

# 17. PASSWORD SECURITY

If passwords are supported:

Never store passwords using reversible encryption.

Use secure password hashing.

Preferred:

```text
Argon2id
```

Use:

* Unique per-user salt
* Strong configurable parameters
* Versioned hashing parameters
* Automatic password hash upgrades
* Rehash on successful authentication when policy changes

Optionally use:

```text
Pepper
```

Store pepper separately in:

* HSM
* KMS
* Secret Vault

Never store the pepper in the user database.

Implement:

* Breached-password detection
* Weak-password detection
* Password policy
* Password history if required
* Rate limiting
* Credential-stuffing protection
* Password spray detection
* Brute-force protection

Do not force arbitrary periodic password resets unless policy or compromise requires it.

---

# 18. IDENTITY DATA MODEL

Never use email as the permanent primary identity identifier.

Every identity must have an immutable unique subject identifier such as:

```text
SubjectId
```

Support:

* Subject ID
* Username
* Primary email
* Multiple emails
* Phone numbers
* Employee ID
* External IDs
* Tenant memberships
* Organization memberships
* Departments
* Job title
* Manager relationship
* Groups
* Roles
* Permissions
* Attributes
* Claims
* External identity links
* Authentication credentials
* Authenticators
* Passkeys
* Devices
* Sessions
* Consents
* Security state
* Lifecycle state
* Metadata

Changing an email address must not change the user's internal identity.

---

# 19. ACCOUNT LIFECYCLE

Support account states beyond Active/Inactive.

At minimum:

```text
PendingInvitation
PendingVerification
Active
Locked
TemporarilySuspended
Disabled
Terminated
Compromised
PasswordResetRequired
MfaEnrollmentRequired
Archived
Deleted
```

Support:

* Scheduled activation
* Scheduled deactivation
* Employment termination
* Account expiration
* Administrative suspension
* Security suspension
* Soft deletion
* Retention policies
* Anonymization
* Restoration
* Joiner workflows
* Mover workflows
* Leaver workflows

---

# 20. MULTI-TENANCY

Design multi-tenancy from the beginning.

Every tenant may have:

* Branding
* Users
* Organizations
* Applications
* Roles
* Groups
* Authentication policies
* Password policies
* MFA policies
* Session policies
* Identity providers
* Domains
* Email configuration
* SMS configuration
* Security configuration
* Custom claims
* Custom login experience
* Compliance settings
* Administrators

Tenant isolation must exist at:

* Database query level
* Application service level
* Authorization level
* Cache level
* Event level
* Audit level
* API level

Never rely only on frontend tenant filtering.

---

# 21. ORGANIZATION MODEL

Support:

```text
Tenant
 ├── Organization
 │    ├── Facility
 │    │    ├── Department
 │    │    └── Team
```

The exact hierarchy should remain flexible.

Support:

* Companies
* Hospitals
* Branches
* Facilities
* Departments
* Teams
* Business units
* Cost centers
* Custom organizational units

---

# 22. CUSTOM DOMAINS

Support tenant-specific authentication domains such as:

```text
login.customer1.com
identity.company.com
auth.hospital.org
```

Provide secure certificate management and domain verification.

---

# 23. IDENTITY FEDERATION

The platform must operate both as:

* Identity Provider
* Identity Broker

Support federation with:

* Microsoft Entra ID
* Google Workspace
* External OIDC providers
* SAML 2.0 Identity Providers
* Active Directory
* LDAP directories where required
* Partner identity systems

Support:

* Account linking
* External identity mapping
* Domain-based IdP discovery
* Home Realm Discovery
* Just-In-Time provisioning
* Claim mapping
* Group mapping
* Role mapping
* Forced enterprise IdP
* External logout
* Federation metadata management
* Certificate rotation

Account linking must be protected from account takeover.

---

# 24. SAML 2.0 SUPPORT

Provide SAML support primarily for:

* Legacy enterprise applications
* Enterprise customer federation
* Older systems

Support:

* SP mode
* IdP mode where required
* Signed assertions
* Signed requests
* Encryption where required
* Metadata import/export
* Certificate rotation
* Attribute mapping
* Single Logout where supported

---

# 25. SCIM 2.0

Implement SCIM provisioning.

Support:

```text
Users
Groups
```

Operations:

```text
Create
Read
Update
Patch
Delete
Search
Filter
Pagination
Bulk where justified
```

Use SCIM for:

* HR → Identity provisioning
* User creation
* User updates
* Department movement
* Group updates
* Role synchronization
* Account deactivation
* Employee termination
* External SaaS provisioning

---

# 26. JOINER / MOVER / LEAVER

Identity lifecycle must support HR-driven workflows.

## Joiner

When an employee joins:

* Create identity
* Assign organization
* Assign department
* Assign baseline groups
* Assign required applications
* Send invitation
* Require MFA enrollment
* Provision downstream applications

## Mover

When an employee changes department:

* Remove obsolete access
* Add new access
* Recalculate role assignments
* Update organizational attributes
* Update SCIM targets
* Record audit event

## Leaver

When employment ends:

* Disable login
* Revoke sessions
* Revoke refresh tokens
* Revoke API credentials
* Remove privileged access
* Deprovision connected applications
* Preserve required audit data
* Apply retention policy

---

# 27. AUTHORIZATION MODEL

Do not implement authorization as only:

```text
if (role == "Admin")
```

Support:

* RBAC
* ABAC
* Permission-based authorization
* Resource-based authorization
* Relationship-based authorization where justified

Use:

```text
Default Deny
Least Privilege
Explicit Grants
```

---

# 28. ROLES AND PERMISSIONS

Support:

* System roles
* Platform roles
* Tenant roles
* Organization roles
* Application roles
* Composite roles
* Groups
* Permission sets
* Direct role assignments
* Group-inherited assignments
* Attribute-based assignment
* Temporary roles
* Role expiration
* Delegation
* Approval-required roles
* Privileged roles
* Dynamic role calculation

The system must be able to answer:

> Why does this user have this permission?

Provide a full authorization inheritance path.

Example:

```text
User
→ Group
→ Department
→ Role
→ Permission
→ Application
```

---

# 29. ABAC — ATTRIBUTE BASED ACCESS CONTROL

Policies should be able to inspect:

* User attributes
* Department
* Hospital
* Tenant
* Role
* Resource owner
* Facility
* Device state
* Risk level
* Time
* Network
* Authentication level

Example:

```text
ALLOW update employee
IF
    user.role == HR_MANAGER
AND user.tenant == employee.tenant
AND user.department == employee.department
AND authentication.age < 10 minutes
```

---

# 30. CENTRAL POLICY ENGINE

Create a central authorization policy engine.

The engine must support:

* Policy creation
* Policy versioning
* Policy publishing
* Policy testing
* Policy simulation
* Policy rollback
* Policy audit history
* Policy decision logging

Separate:

```text
Policy Decision Point
Policy Enforcement Point
Policy Information Point
Policy Administration Point
```

where architecture benefits from these boundaries.

---

# 31. PRIVILEGED ACCESS

Privileged accounts must receive stronger security controls.

Examples:

* Platform Super Admin
* Security Admin
* Tenant Admin
* Identity Admin
* Key Administrator

Require, where appropriate:

* Passkeys
* Security keys
* Recent reauthentication
* Shorter session timeout
* No persistent trusted device
* IP restrictions
* Network restrictions
* Approval workflow
* Just-in-Time elevation
* Time-limited privileges
* Full audit
* Security notification

---

# 32. JUST-IN-TIME PRIVILEGED ACCESS

Support temporary privilege elevation.

Example:

```text
User requests:
Production Security Administrator

Duration:
30 minutes

Reason:
Emergency incident investigation

Approver:
Security Manager
```

After expiration:

```text
Privileges automatically revoked.
```

All elevation must be audited.

---

# 33. SEPARATION OF DUTIES

Implement Separation of Duties.

Prevent dangerous combinations such as:

```text
User Management
+
Audit Log Deletion
```

or:

```text
Payment Creation
+
Payment Approval
```

where business policy forbids the combination.

Support:

* Static SoD
* Dynamic SoD
* Approval workflows
* Conflict reporting

---

# 34. TOKEN ARCHITECTURE

Implement clear token responsibilities.

## Access Token

Must:

* Be short-lived
* Contain only necessary claims
* Have explicit audience
* Have explicit issuer
* Have expiry
* Support permissions/scopes where appropriate

## ID Token

Must represent authentication information.

Do NOT use ID Tokens as generic API authorization tokens.

## Refresh Token

Must support:

* Rotation
* Reuse detection
* Revocation
* Device/session binding where applicable
* Expiration
* Family tracking

Never allow unlimited permanent refresh tokens.

---

# 35. TOKEN CLAIMS

Use claims such as:

```text
iss
sub
aud
exp
iat
nbf
jti
scope
client_id
tenant_id
acr
amr
auth_time
```

Only include business claims when necessary.

Avoid sensitive data inside JWTs.

Specifically avoid casually placing:

* Medical records
* Diagnoses
* Financial balances
* Salaries
* Bank details
* Private PII
* Secrets

inside tokens.

---

# 36. TOKEN REPLAY PROTECTION

Where security requirements justify it, support:

* DPoP
* mTLS-bound tokens
* Token replay detection
* Refresh token reuse detection
* Session-bound token families

---

# 37. CRYPTOGRAPHIC KEY MANAGEMENT

Signing and encryption keys must not be simple files copied to servers.

Integrate with:

* HSM
* Cloud KMS
* Enterprise Vault
* Secret Management Platform

Support:

* Signing keys
* Encryption keys
* Key IDs
* JWKS publication
* Automated rotation
* Rotation overlap
* Key expiration
* Emergency rotation
* Key revocation
* Key audit
* Backup strategy
* Recovery strategy
* Crypto agility

Do not hardcode cryptographic keys.

---

# 38. CLIENT AUTHENTICATION

Confidential clients should support:

```text
private_key_jwt
mTLS
```

and client secrets where appropriate.

When client secrets are used:

* Generate cryptographically strong secrets
* Show secret only when appropriate
* Store securely
* Never log secret
* Support expiration
* Support rotation
* Support overlapping credentials during migration
* Audit creation
* Audit deletion
* Track last use

---

# 39. SESSION MANAGEMENT

Implement centralized session management.

Each session should track:

* Session ID
* User
* Tenant
* Application
* Device
* Browser
* IP
* Approximate location
* Authentication method
* Authentication time
* Last activity
* Created time
* Expiration
* Risk
* MFA state
* Device trust state

Users must be able to:

* View active sessions
* Logout one session
* Logout one application
* Logout one device
* Logout everywhere

Administrators must be able to:

* Revoke user sessions
* Revoke application sessions
* Revoke compromised sessions

---

# 40. SESSION POLICY

Support:

* Idle timeout
* Absolute timeout
* Sliding expiration where appropriate
* Reauthentication interval
* Privileged session duration
* Remember-device duration
* Persistent login policy
* Risk-triggered revocation

Different applications may have different session requirements.

Example:

```text
Public Portal:
8 hours

HR:
4 hours

Finance:
1 hour

Security Administration:
15 minutes
```

---

# 41. SINGLE LOGOUT

Implement real SSO logout.

Support:

* Local logout
* Application logout
* Central SSO logout
* Logout everywhere
* RP-Initiated Logout
* Front-Channel Logout
* Back-Channel Logout

Connected applications must be able to terminate their own sessions when required.

---

# 42. USER SECURITY CENTER

Provide a self-service security portal.

Sections:

```text
Profile
Emails
Phone Numbers
Password
Passkeys
MFA Methods
Recovery Codes
Trusted Devices
Active Sessions
Login History
Connected Applications
External Accounts
Consents
Security Alerts
Personal API Tokens if permitted
Account Data
Privacy
Account Deletion Request
```

---

# 43. ACCOUNT RECOVERY

Treat recovery as a high-security subsystem.

Support:

* Forgot password
* Lost TOTP
* Lost passkey
* Lost security key
* Recovery codes
* Alternative verified channel
* Admin-assisted recovery
* High-risk recovery workflow
* Identity verification workflow

Important rule:

> Account recovery must not become an easier path for account takeover than normal authentication.

Sensitive recovery actions should trigger security notifications.

---

# 44. REGISTRATION

Support configurable registration models:

* No public registration
* Public registration
* Invitation-only
* Admin-created accounts
* HR-provisioned accounts
* Enterprise federation-only accounts

Support:

* Email verification
* Phone verification
* Domain restrictions
* Approval workflow
* Terms acceptance
* Privacy policy acceptance
* Mandatory MFA enrollment
* Mandatory passkey enrollment

---

# 45. INVITATION SYSTEM

Invitation tokens must be:

* Cryptographically random
* One-time use
* Expiring
* Revocable
* Audited

Store token hashes where appropriate instead of raw tokens.

Support:

* User invitation
* Organization invitation
* Tenant invitation
* Bulk invitation
* Role-specific invitation

---

# 46. CONSENT MANAGEMENT

Implement user and administrative consent.

Applications may request scopes such as:

```text
openid
profile
email
employee.read
payroll.read
hospital.read
```

Support:

* User consent
* Admin consent
* Pre-approved first-party applications
* Consent versioning
* Consent revocation
* Terms version
* Privacy version
* Consent timestamp

Users must be able to view connected applications and revoke consent where appropriate.

---

# 47. CLAIM MANAGEMENT

Create a centralized claim catalog.

Avoid having every application invent incompatible claim names.

Examples:

```text
tenant_id
organization_id
employee_id
facility_id
department_id
roles
permissions
```

Support claim mapping from:

* Internal identity
* LDAP
* Active Directory
* SAML
* External OIDC
* HR system

---

# 48. CLAIM MINIMIZATION

Each application receives only information it needs.

Do not send every user attribute to every client.

Implement:

* Scope-based claim release
* Audience-based filtering
* Policy-based claim release
* Tenant restrictions
* Privacy controls

---

# 49. DEVICE MANAGEMENT

Support registered and trusted devices.

Track:

* Device ID
* User
* Device name
* Browser
* OS
* Device type
* Last seen
* Registration time
* Trusted status
* Managed status
* Certificate state
* Risk state

Allow:

* Trust
* Revoke trust
* Remove device
* Force reauthentication
* Revoke all device sessions

Device fingerprints must only be considered risk signals, not perfect identifiers.

---

# 50. MANAGED DEVICE / CONDITIONAL ACCESS

Allow policies such as:

```text
ALLOW Payroll Admin
ONLY IF
    device.managed == true
AND device.risk == low
AND authentication.method == passkey
```

Integrate with MDM in the future if needed.

---

# 51. SECURITY NOTIFICATIONS

Send security alerts for:

* New device
* New location
* Password changed
* Email changed
* MFA added
* MFA removed
* Passkey added
* Passkey removed
* Recovery codes regenerated
* External account linked
* Suspicious login
* Account recovery
* Admin role granted
* Privileged role activated
* Account locked

Notifications should include safe context such as:

* Time
* Approximate location
* Device
* Browser

Provide:

```text
This wasn't me
```

workflow where appropriate.

---

# 52. AUDIT LOGGING

Maintain detailed audit trails.

Audit events must cover:

* Login success
* Login failure
* Logout
* MFA challenge
* MFA failure
* Passkey registration
* Passkey removal
* Password change
* Password reset
* Account recovery
* User creation
* User update
* User disable
* Role assignment
* Permission change
* Policy change
* Client creation
* Client modification
* Client secret rotation
* Signing key rotation
* SCIM actions
* Federation actions
* Session revocation
* Security events
* Administrative changes

Audit event fields should include:

```text
EventId
Timestamp
Actor
ActorType
Subject
Action
Target
Tenant
Organization
Application
IP
UserAgent
CorrelationId
RequestId
Result
RiskLevel
Source
OldValues
NewValues
Metadata
```

Never log:

* Passwords
* Raw refresh tokens
* Access tokens
* Client secrets
* OTP values
* Private keys

---

# 53. IMMUTABLE AUDIT STRATEGY

Protect audit records from modification.

Consider:

* Append-only storage
* Restricted write path
* Hash chaining
* WORM-compatible storage
* External SIEM forwarding
* Separate audit database
* Long-term archival

Audit retention must be configurable.

---

# 54. SIEM INTEGRATION

Integrate with platforms such as:

* Microsoft Sentinel
* Splunk
* Elastic
* Wazuh
* Other enterprise SIEM systems

Forward important security events.

Detect patterns including:

* Brute force
* Password spraying
* Credential stuffing
* Impossible travel
* MFA fatigue
* Token reuse
* Privilege escalation
* Unusual administrator activity
* Mass identity changes
* Unusual service account activity
* Suspicious recovery actions
* Federation anomalies

---

# 55. RATE LIMITING

Apply endpoint-specific rate limiting.

Protect:

```text
/login
/authorize
/token
/password-reset
/forgot-password
/register
/verify-email
/resend-code
/mfa
/totp
/device
/userinfo
/introspection
/admin
```

Rate limiting must consider combinations of:

* IP
* User
* Tenant
* Client
* Device
* Endpoint
* Risk level

Implement:

* Progressive throttling
* Temporary lockouts
* Abuse detection
* Distributed rate limiting

Do not use CAPTCHA as the primary security control.

---

# 56. WEB SECURITY

Implement:

* HTTPS only
* Modern TLS
* HSTS
* CSP
* CSRF protection
* XSS protection
* Clickjacking protection
* Strict CORS
* Secure cookie configuration
* Input validation
* Output encoding
* SSRF defense
* Open redirect prevention
* Safe error handling
* Content-Type validation
* Request size limits

Redirect URI validation must use exact matching except where standards explicitly allow otherwise.

Never allow arbitrary redirect URLs.

---

# 57. ADMINISTRATIVE PORTAL

Create a dedicated administrative portal.

Prefer architectural isolation such as:

```text
identity-admin.company.com
```

The Admin Portal must provide:

* Users
* Tenants
* Organizations
* Groups
* Roles
* Permissions
* Applications
* Scopes
* Claims
* Policies
* Sessions
* Devices
* Identity Providers
* Domains
* MFA configuration
* Passkey policies
* Service Accounts
* SCIM
* Client credentials
* Certificates
* Signing key metadata
* Audit logs
* Security alerts
* Risk events
* Branding
* Email configuration
* SMS configuration
* Localization
* System health
* Feature flags
* Login policies

Admin accounts must use stronger authentication requirements.

---

# 58. DELEGATED ADMINISTRATION

Support scoped administration.

Examples:

```text
Platform Admin
Tenant Admin
Organization Admin
Hospital Admin
Facility Admin
Department Admin
Help Desk
Security Auditor
Application Administrator
Identity Administrator
```

Examples:

Help Desk may:

* Unlock user
* Start account recovery
* Reset MFA if policy permits

but must NOT automatically be able to:

* Grant itself Super Admin
* Change signing keys
* Disable audit logs
* Access unrelated tenants

---

# 59. APPROVAL WORKFLOWS

Sensitive operations should support approval.

Examples:

* Assign Super Admin
* Remove MFA from privileged account
* Change federation configuration
* Change global authentication policy
* Disable critical security control
* Activate privileged access

Support Four-Eyes Principle.

Store:

* Requester
* Approver
* Reason
* Requested duration
* Decision
* Timestamp
* Audit reference

---

# 60. BREAK-GLASS ACCOUNTS

Provide emergency administrator accounts.

These accounts must:

* Be highly restricted
* Avoid dependence on external federation
* Use hardware security keys
* Use strong offline-protected credentials
* Trigger immediate security alerts
* Be periodically tested
* Have documented emergency procedures

Usage must always be considered a security event.

---

# 61. HIGH AVAILABILITY

The SSO platform is critical infrastructure.

It must NOT be a single point of failure.

Design:

```text
                 Load Balancer
                      │
        ┌─────────────┼─────────────┐
        │             │             │
   Identity #1   Identity #2   Identity #3
        │             │             │
        └─────────────┼─────────────┘
                      │
             Distributed Services
                      │
       ┌──────────────┼──────────────┐
       │              │              │
   Database HA     Redis HA       KMS/HSM
```

Support:

* Multiple application nodes
* Stateless processing where practical
* Database replication
* Distributed session infrastructure
* Distributed cache
* Health checks
* Load balancing
* Multi-zone deployment
* Rolling deployments
* Automatic failover

---

# 62. BUSINESS CONTINUITY

APIs should not necessarily require the Identity Provider database to be online for every API request.

For suitable architectures:

```text
API
→ validate Access Token signature locally
→ validate issuer
→ validate audience
→ validate expiry
→ validate authorization
```

Cache trusted JWKS appropriately.

This allows already authenticated users to continue using APIs during limited identity-service disruption, according to token lifetime and policy.

---

# 63. DISASTER RECOVERY

Implement a full DR strategy.

Include:

* Encrypted backups
* Database backups
* Point-in-time recovery
* Off-site backup
* Cross-region copies where appropriate
* Key backup strategy
* Redis reconstruction strategy
* Configuration backup
* Infrastructure-as-Code
* DR environment
* Failover procedure
* Restore procedure
* Periodic DR drills

Explicitly define:

```text
RPO
RTO
```

Run actual restore tests.

A backup that has never been restored is not considered verified.

---

# 64. REDIS / DISTRIBUTED STATE

Use Redis or equivalent for suitable transient/distributed workloads.

Potential uses:

* Sessions
* OAuth transaction state
* Nonce
* PKCE temporary state
* Distributed rate limiting
* Distributed locks
* Short-lived authorization data
* Temporary challenges
* Caches

Do NOT use Redis as the permanent authoritative identity database.

---

# 65. DATABASE DESIGN

Create normalized logical modules for:

* Users
* Identities
* User emails
* User phones
* Credentials
* Authenticators
* Passkeys
* Tenants
* Organizations
* Memberships
* Applications
* OAuth clients
* Redirect URIs
* Client credentials
* Scopes
* Claims
* Roles
* Permissions
* Role assignments
* Group memberships
* Sessions
* Devices
* Consents
* Federated identities
* Identity providers
* Invitations
* Recovery
* Policies
* Service accounts
* SCIM mappings
* Webhooks
* Security events
* Risk events
* Audit metadata
* Signing key metadata

Implement:

* Foreign keys
* Appropriate unique constraints
* Indexes
* Optimistic concurrency
* Audit columns
* Soft deletion where needed
* Encryption for sensitive attributes

---

# 66. DATA ENCRYPTION

Protect data:

## In Transit

Use TLS.

## At Rest

Use:

* Database encryption where available
* Disk encryption
* Field-level encryption for sensitive data
* KMS-controlled key management

Highly sensitive fields should have additional protections.

---

# 67. PRIVACY BY DESIGN

Implement:

* Data minimization
* Purpose limitation
* Retention policies
* PII classification
* Consent tracking
* Data export
* Data deletion workflow
* Anonymization
* Tenant-specific retention policies
* Audit retention controls

Avoid collecting unnecessary identity information.

---

# 68. PAIRWISE IDENTIFIERS

Where privacy requires it, support pairwise or application-specific subject identifiers.

This prevents unrelated applications from automatically correlating the same user.

---

# 69. DEVELOPER PORTAL

Build a Developer Portal.

Provide:

* Integration documentation
* OIDC endpoints
* Discovery URL
* JWKS URL
* Client registration workflow
* Available scopes
* Available claims
* API documentation
* Example integrations
* SDK samples
* BFF integration guidance
* Mobile integration guidance
* SAML documentation
* SCIM documentation
* Webhook documentation
* Test credentials
* Test environment
* Integration health tester

A new application should be integratable without modifying the Identity Core.

---

# 70. WEBHOOK / EVENT PLATFORM

Generate identity events such as:

```text
user.created
user.updated
user.disabled
user.deleted
user.login
user.login.failed
user.password.changed
user.mfa.changed
user.passkey.added
role.assigned
role.revoked
session.created
session.revoked
identity.linked
risk.detected
application.created
```

Webhooks must support:

* Signing
* Retries
* Exponential backoff
* Idempotency
* Delivery status
* Failure history
* Dead-letter handling
* Secret rotation

---

# 71. EVENT-DRIVEN ARCHITECTURE

Where appropriate, publish security and lifecycle events to a message broker.

Examples:

* Kafka
* RabbitMQ
* Azure Service Bus
* AWS SNS/SQS
* equivalent enterprise messaging system

Do not block critical login requests on noncritical asynchronous work.

For example:

```text
Successful Login
    ↓
Return Response

Meanwhile:
    ↓
Audit Event
Security Analytics
Notification
Metrics
```

---

# 72. NOTIFICATION SERVICE

Support:

* Email
* SMS
* Push notifications
* In-app notifications

Templates must support:

* Tenant branding
* Localization
* Arabic
* English
* RTL/LTR
* Template versioning

Sensitive OTP values must never appear in logs.

---

# 73. LOCALIZATION

Support at minimum:

```text
Arabic
English
```

Must correctly support:

* RTL
* LTR
* Localized validation
* Dates
* Time zones
* Number formatting
* Login UI
* Admin UI
* User Security Center
* Email templates
* SMS templates
* Error messages

---

# 74. ACCESSIBILITY

Follow WCAG principles.

Support:

* Keyboard navigation
* Screen readers
* Focus management
* Accessible MFA flows
* Accessible passkey enrollment
* Semantic HTML
* Proper contrast
* Error descriptions

Never communicate security state only through color.

---

# 75. WHITE LABELING

Support per-tenant branding:

* Logo
* Favicon
* Colors
* Background
* Company name
* Login text
* Footer
* Terms link
* Privacy link
* Support information
* Email design
* Security page branding
* MFA branding
* Custom domain

---

# 76. OBSERVABILITY

Implement enterprise-grade observability.

Metrics should include:

* Login throughput
* Login success rate
* Login failure rate
* Authentication latency
* Token issuance latency
* Refresh latency
* MFA success rate
* MFA failure rate
* Federation failure rate
* Active sessions
* New session rate
* Lockout rate
* Password reset rate
* Suspicious login count
* Token reuse count
* Rate-limit blocks
* Database latency
* Redis latency
* External IdP latency

---

# 77. DISTRIBUTED TRACING

Use distributed tracing.

Every request should support correlation across:

```text
Browser
→ BFF
→ Identity Platform
→ API Gateway
→ Backend Service
```

Use:

```text
TraceId
SpanId
CorrelationId
RequestId
```

Prefer OpenTelemetry-compatible telemetry.

---

# 78. STRUCTURED LOGGING

Use structured logs.

Do not rely on plain free-text logs.

Log useful metadata while excluding credentials.

Support centralized log aggregation.

---

# 79. ALERTING

Create alerts for:

* Authentication error spikes
* Token issuance failure
* Database failure
* Redis failure
* Federation failure
* High login latency
* Password spray
* Credential stuffing
* Token reuse
* Large number of account lockouts
* Super Admin changes
* Signing key problems
* Certificate expiration
* Backup failure
* DR replication failure

---

# 80. KEY / SECRET ROTATION

All secrets must support rotation without downtime.

This includes:

* Signing keys
* Encryption keys
* Database credentials
* SMTP credentials
* SMS credentials
* OAuth client secrets
* Federation certificates
* API secrets
* Webhook secrets

Use overlapping credentials during rotation when needed.

Every rotation process requires a documented runbook.

---

# 81. ENVIRONMENT SEPARATION

Maintain completely separate environments:

```text
Development
Testing
Staging
Production
```

Each environment must have separate:

* Issuer
* Domain
* Database
* Redis
* Signing keys
* Encryption keys
* OAuth clients
* Secrets
* Federation configuration

Production tokens must not be valid in Staging.

---

# 82. API SECURITY

Every API must independently enforce authorization.

Never rely on frontend visibility.

Flow:

```text
Request
→ Authentication validation
→ Token validation
→ Audience validation
→ Permission evaluation
→ Policy evaluation
→ Tenant evaluation
→ Resource evaluation
→ Business operation
```

Frontend UI permissions are for UX only.

The backend is the authority.

---

# 83. API GATEWAY

Where appropriate, use an API Gateway for:

* TLS termination
* Routing
* Rate limiting
* Correlation
* Request size limits
* Basic token validation
* Security headers
* WAF integration

Do not place all business authorization exclusively inside the gateway.

---

# 84. ZERO TRUST

Apply Zero Trust assumptions:

Never automatically trust requests because they come from:

* Internal network
* VPN
* Known server
* Employee device

Always evaluate identity and authorization.

Use context-aware controls where justified.

---

# 85. SOFTWARE ARCHITECTURE

Do NOT unnecessarily split the identity platform into dozens of microservices from day one.

Prefer a strong modular architecture with clear bounded contexts.

Possible logical modules:

```text
Identity Core
Authentication
Authorization Server
Federation
MFA
Passkeys
Authorization
Risk
Provisioning
Sessions
Devices
Applications
Tenants
Organizations
Notifications
Audit
Administration
```

Separate modules physically only when justified by:

* Independent scaling
* Security boundary
* Deployment requirements
* Operational ownership
* Compliance

Avoid distributed-system complexity without business value.

---

# 86. PERFORMANCE

Design for high throughput.

Use:

* Horizontal scaling
* Database indexing
* Query optimization
* Connection pooling
* Async I/O
* Distributed cache
* Efficient JWT validation
* JWKS caching
* Metadata caching
* Asynchronous audit
* Asynchronous notifications
* Message queues
* Pagination

Never load huge identity datasets into memory unnecessarily.

---

# 87. CACHE STRATEGY

Cache suitable data such as:

* Public signing keys
* Application configuration
* Scope metadata
* Policy metadata
* Tenant configuration
* Identity provider metadata

Define:

* TTL
* Invalidation
* Versioning
* Fail-safe behavior

Never let stale cache bypass revoked security policy indefinitely.

---

# 88. SECURITY TESTING

Implement serious security testing.

Required:

* Unit tests
* Integration tests
* End-to-end tests
* OAuth protocol tests
* OIDC protocol tests
* Federation tests
* SAML tests
* SCIM tests
* Authorization tests
* Tenant-isolation tests
* Load tests
* Stress tests
* Chaos tests
* Penetration tests
* Dependency scanning
* SAST
* DAST
* Secret scanning
* Container scanning
* Infrastructure scanning
* Fuzz testing

---

# 89. SECURITY ATTACK TEST CASES

Explicitly test:

* JWT algorithm confusion
* Invalid issuer
* Invalid audience
* Expired token
* Future nbf
* Modified JWT
* Stolen refresh token
* Refresh token reuse
* CSRF
* XSS
* SSRF
* Open redirects
* Redirect URI manipulation
* PKCE downgrade
* OAuth state bypass
* Nonce replay
* Session fixation
* Session hijacking
* Account enumeration
* Password spraying
* Credential stuffing
* MFA bypass
* Recovery bypass
* Privilege escalation
* Horizontal authorization bypass
* Vertical authorization bypass
* Tenant escape
* SAML signature attacks
* Federation account-linking attacks

---

# 90. OPENID CONFORMANCE

Where possible, validate the implementation against official OpenID Foundation conformance test suites.

Test:

* Authorization Server
* OpenID Provider
* Relying Party behavior
* Discovery
* Token handling
* Logout
* PKCE
* Security profiles

Do not claim standards compliance without actual compatibility tests.

---

# 91. LOAD TESTING

Test scenarios such as:

```text
10,000 concurrent login attempts
100,000 active sessions
1,000 token requests/sec
5,000 token validations/sec
Mass logout
Federation outage
Redis failure
Database failover
Key rotation under traffic
```

Actual target values must later be calibrated to infrastructure requirements.

---

# 92. CHAOS ENGINEERING

Test controlled failures:

* Identity node failure
* Redis failure
* Database replica failure
* Database primary failure
* External IdP failure
* DNS failure
* Certificate failure
* Message broker failure
* Notification provider failure

Security must fail safely.

---

# 93. RECOVERY PROCEDURES

Document recovery procedures for:

* Database corruption
* Signing key compromise
* Signing key loss
* Refresh token compromise
* Admin account compromise
* External IdP compromise
* Tenant compromise
* Federation certificate expiration
* Mass session theft
* Data center outage
* Region outage

---

# 94. SECURITY ADMINISTRATIVE ACTIONS

High-risk administrative actions must support:

* Explicit reason
* Reauthentication
* MFA
* Optional approval
* Audit logging
* Security notification

Examples:

```text
Grant Super Admin
Disable MFA
Delete authentication credential
Change token policy
Rotate signing key
Add external Identity Provider
Change trusted redirect URL
```

---

# 95. USER ENUMERATION PROTECTION

Authentication and recovery endpoints must not casually expose whether an account exists.

Use controlled responses such as:

```text
If an account exists, instructions have been sent.
```

Ensure timing differences do not create easy enumeration channels.

---

# 96. BRUTE-FORCE DEFENSE

Implement layered defenses:

```text
IP throttling
Account throttling
Device throttling
Risk engine
Progressive delay
Temporary lockout
Security alert
```

Avoid permanent denial of service through attacker-induced account lockouts.

---

# 97. EMAIL CHANGE SECURITY

Changing a primary email should require:

* Current authentication
* Reauthentication
* MFA for sensitive accounts
* Verification of new email
* Security notification to old email
* Audit event
* Optional session revocation

---

# 98. MFA RESET SECURITY

Resetting MFA is equivalent to changing an authentication credential.

Require strong verification.

Administrators resetting MFA must have explicit permission.

Privileged-user MFA resets may require dual approval.

---

# 99. API TOKENS / PERSONAL ACCESS TOKENS

If supported, personal tokens must include:

* Name
* Owner
* Scopes
* Expiration
* Created time
* Last used
* Revocation
* Optional IP restrictions

Never issue permanent unrestricted tokens by default.

Store only token hashes where possible.

---

# 100. DATA RETENTION

Define retention separately for:

* Authentication events
* Audit events
* Security events
* Sessions
* Revoked tokens
* Invitations
* Recovery attempts
* Deleted users
* Federation metadata
* Device history

Policies must be configurable.

---

# 101. SOFTWARE SUPPLY CHAIN SECURITY

Implement:

* Dependency pinning
* Vulnerability scanning
* SBOM
* Trusted package sources
* Artifact signing
* CI/CD security
* Secret scanning
* Build provenance where practical

---

# 102. CI/CD

Use automated CI/CD.

Pipelines must include:

```text
Build
Unit Tests
Integration Tests
Security Scan
Dependency Scan
Secret Scan
Container Scan
Infrastructure Validation
Artifact Signing
Deployment
Smoke Tests
Health Validation
```

Production deployments require controlled authorization.

---

# 103. INFRASTRUCTURE AS CODE

Provision infrastructure through IaC such as:

* Terraform
* Pulumi
* Bicep
* CloudFormation

Infrastructure changes must be version-controlled.

---

# 104. ADMIN AUDIT SEARCH

Provide powerful audit search.

Filters should include:

* User
* Admin
* Tenant
* Organization
* Application
* Event type
* IP
* Date range
* Result
* Risk level
* Correlation ID

Allow secure export for authorized users.

---

# 105. SECURITY DASHBOARD

Create security dashboards with:

* Failed logins
* Suspicious logins
* Locked accounts
* MFA adoption
* Passkey adoption
* High-risk sessions
* Privileged account usage
* Password resets
* Active sessions
* New devices
* Token reuse incidents
* Federation errors

---

# 106. IDENTITY GOVERNANCE

Prepare for identity governance capabilities.

Support future:

* Access reviews
* Role certification
* Manager reviews
* Application-owner reviews
* Dormant account detection
* Dormant permission detection
* Orphaned accounts
* Excessive privileges
* Separation-of-duty violations
* Access recertification campaigns

---

# 107. ACCESS REVIEWS

Allow workflows such as:

```text
Every 90 days:
Manager reviews employee access.

Every 30 days:
Security reviews Super Admin access.
```

Track:

* Reviewer
* Decision
* Reason
* Deadline
* Escalation
* Automatic revocation

---

# 108. SSO USER EXPERIENCE

Login UX must be professional.

Possible flow:

```text
Application
    ↓
SSO
    ↓
Tenant Discovery
    ↓
Authentication Method
    ↓
Risk Analysis
    ↓
MFA if required
    ↓
Consent if required
    ↓
Application
```

Avoid unnecessary friction while preserving security.

---

# 109. HOME REALM DISCOVERY

Allow automatic identity provider discovery.

Example:

```text
user@hospital.org
```

may automatically route authentication to:

```text
Hospital Microsoft Entra ID
```

while:

```text
user@company.com
```

routes to another configured IdP.

---

# 110. ARCHITECTURE REFERENCE

Target architecture:

```text
                           ┌─────────────────────────┐
                           │   Users / Employees     │
                           └────────────┬────────────┘
                                        │
                                HTTPS / WebAuthn
                                        │
                           ┌────────────▼────────────┐
                           │    Identity Edge        │
                           │ WAF + Rate Limit + LB   │
                           └────────────┬────────────┘
                                        │
                ┌───────────────────────▼──────────────────────┐
                │          Identity Platform Cluster           │
                │                                              │
                │ OAuth / OpenID Connect Authorization Server  │
                │ Authentication Engine                        │
                │ MFA / Passkeys                               │
                │ Federation Broker                            │
                │ Session Management                           │
                │ Token Service                                │
                │ Risk Engine                                  │
                │ Policy / Authorization Engine                │
                │ SCIM Provisioning                            │
                └────────┬────────────┬─────────────┬─────────┘
                         │            │             │
                    ┌────▼────┐  ┌────▼─────┐  ┌────▼─────┐
                    │ DB HA   │  │ Redis HA │  │ KMS/HSM  │
                    └────┬────┘  └──────────┘  └──────────┘
                         │
            ┌────────────┼──────────────────────────────┐
            │            │                              │
            ▼            ▼                              ▼
      Microsoft/AD   Google/SAML                    SIEM / SOC
      External IdPs  Enterprise IdPs                Audit Platform
```

Application architecture:

```text
Angular / React
      │
      ▼
     BFF
      │
      ▼
API Gateway
      │
      ▼
Backend APIs
```

Mobile:

```text
Mobile App
    │
OIDC + PKCE
    │
    ▼
Identity Platform
    │
    ▼
Backend APIs
```

Services:

```text
Backend Service
      │
Client Credentials /
Workload Identity
      │
      ▼
Backend API
```

---

# 111. NON-NEGOTIABLE SECURITY PRINCIPLES

The following principles are mandatory:

1. Standards over proprietary authentication protocols.
2. Authorization Code + PKCE.
3. BFF for sensitive browser applications.
4. No refresh token in browser storage.
5. No client secret in frontend applications.
6. Passkeys/WebAuthn supported from the beginning.
7. MFA policy engine.
8. Adaptive authentication.
9. Strong account recovery.
10. Least privilege.
11. Default deny.
12. Backend authorization enforcement.
13. Multi-tenant isolation.
14. Cryptographic key management through KMS/HSM/Vault.
15. Short-lived access tokens.
16. Refresh token rotation.
17. Refresh token reuse detection.
18. Complete auditability.
19. Distributed rate limiting.
20. High availability.
21. Disaster recovery.
22. Security monitoring.
23. Automated key rotation.
24. Secure software supply chain.
25. Production-level observability.

---

# 112. REQUIRED ENGINEERING DOCUMENTATION

Before implementing business code, generate the following documentation.

## Architecture Documents

* System Context Diagram
* Container Diagram
* Component Diagram
* Deployment Diagram
* Authentication Flow Diagrams
* Authorization Flow Diagrams
* Token Lifecycle Diagram
* Session Lifecycle Diagram
* Account Recovery Flow
* Federation Flow
* SCIM Provisioning Flow
* MFA Flow
* Passkey Flow
* Risk Engine Flow
* Admin Approval Flow

## Security Documents

* Threat Model
* Trust Boundary Diagram
* STRIDE analysis
* Attack Surface Analysis
* Security Requirements
* Key Management Strategy
* Secrets Management Strategy
* Token Security Strategy
* Session Security Strategy
* Incident Response Strategy
* Backup/Recovery Strategy

## Data Documents

* ERD
* Entity definitions
* Relationships
* Index strategy
* Retention strategy
* Encryption strategy

## API Documents

* Endpoint catalog
* OAuth endpoints
* Admin APIs
* User APIs
* SCIM APIs
* Federation APIs
* Audit APIs
* Security APIs
* OpenAPI specification

---

# 113. IMPLEMENTATION PHASES

Do NOT attempt to implement the entire platform in a single uncontrolled step.

Work phase by phase.

---

## PHASE 0 — REQUIREMENTS & THREAT MODEL

Produce:

* Business requirements
* Security requirements
* Compliance requirements
* User categories
* Administrator categories
* Application categories
* Trust boundaries
* Threat model
* Data classification

### Validation Gate

Do not continue until:

* Trust boundaries are clear.
* Token ownership is clear.
* Browser security architecture is clear.
* Tenant isolation strategy is clear.

---

## PHASE 1 — FOUNDATION

Implement:

* Solution architecture
* Database
* Caching
* Configuration
* Logging
* Error handling
* Result pattern
* Validation
* Authorization foundation
* Audit foundation
* Distributed tracing
* Health checks
* Secrets integration
* Cryptography abstraction

### Validation Gate

Verify:

* Production configuration separation
* Secure secret loading
* Database transactions
* Concurrency
* Audit pipeline
* Health checks
* Structured logs
* Trace correlation

---

## PHASE 2 — IDENTITY CORE

Implement:

* User entity
* Identity profile
* Emails
* Phones
* Tenant membership
* Organization membership
* User lifecycle
* User status
* External identity links

### Validation Gate

Verify:

* Immutable Subject ID
* No email-as-primary-identity design
* Multi-tenant boundaries
* Account lifecycle transitions

---

## PHASE 3 — AUTHENTICATION

Implement:

* Password authentication
* Password hashing
* Rate limiting
* Login attempts
* Lockouts
* Breached-password controls
* Security events

Then:

* TOTP
* Recovery codes
* Passkeys/WebAuthn
* MFA policy engine

### Validation Gate

Run:

* Brute-force tests
* Enumeration tests
* MFA bypass tests
* Password storage review
* Passkey integration tests

---

## PHASE 4 — OAUTH / OIDC SERVER

Implement:

* Discovery
* Authorization endpoint
* Token endpoint
* UserInfo
* JWKS
* Revocation
* Introspection
* PKCE
* Authorization Code
* Refresh rotation
* Client authentication
* Token validation

### Validation Gate

Run protocol conformance tests.

---

## PHASE 5 — SESSION SYSTEM

Implement:

* Central sessions
* Browser session cookie
* BFF integration
* Device/session view
* Revocation
* Logout
* Global logout
* OIDC logout mechanisms

### Validation Gate

Test:

* Session fixation
* Session stealing
* Revocation
* Logout propagation
* CSRF

---

## PHASE 6 — APPLICATION REGISTRY

Implement:

* Clients
* Redirect URIs
* Scopes
* Claims
* Client credentials
* Certificates
* Token policies
* Application owners

### Validation Gate

Verify:

* Redirect URI security
* Client isolation
* Credential rotation

---

## PHASE 7 — AUTHORIZATION

Implement:

* Permissions
* Roles
* Groups
* Role inheritance
* RBAC
* ABAC
* Resource authorization
* Policy engine
* Authorization decisions

### Validation Gate

Run:

* Horizontal privilege escalation tests
* Vertical privilege escalation tests
* Tenant-isolation tests

---

## PHASE 8 — FEDERATION

Implement:

* External OIDC
* Microsoft Entra ID
* Google
* SAML
* Active Directory integration
* Claim mapping
* Account linking
* Home Realm Discovery

### Validation Gate

Test:

* Federation account takeover
* Claim injection
* Signature validation
* Certificate rollover
* Logout

---

## PHASE 9 — SCIM & PROVISIONING

Implement:

* SCIM Users
* SCIM Groups
* JML lifecycle
* External application provisioning
* HR integration hooks

### Validation Gate

Verify:

* Idempotency
* Deprovisioning
* Group sync
* Auditability

---

## PHASE 10 — RISK ENGINE

Implement:

* Risk signals
* Risk scoring
* Login policy decisions
* Step-up authentication
* Suspicious session detection

### Validation Gate

Simulate:

* New device
* Impossible travel
* Password spray
* Credential stuffing
* MFA fatigue

---

## PHASE 11 — ADMIN PORTAL

Build:

* User management
* Tenant management
* Organization management
* Application management
* Role management
* Policy management
* Federation management
* Security management
* Audit search
* Risk dashboard

### Validation Gate

Verify:

* Admin permission isolation
* Tenant isolation
* Reauthentication
* Approval workflows

---

## PHASE 12 — USER SECURITY CENTER

Build:

* Profile
* Password
* Passkeys
* MFA
* Recovery codes
* Devices
* Sessions
* Login history
* Applications
* Consents

---

## PHASE 13 — OBSERVABILITY & SIEM

Implement:

* Metrics
* Tracing
* Dashboards
* Alerts
* SIEM export
* Security detections

---

## PHASE 14 — HA / DR

Implement:

* Horizontal scaling
* Database HA
* Redis HA
* KMS/HSM
* Load balancing
* Backups
* PITR
* DR environment

Run actual failure simulations.

---

## PHASE 15 — SECURITY HARDENING

Run:

* Penetration testing
* SAST
* DAST
* Dependency scan
* Container scan
* Secret scan
* Fuzz tests
* OAuth attacks
* JWT attacks
* Privilege escalation tests
* Multi-tenant tests

---

## PHASE 16 — PERFORMANCE & CHAOS TESTING

Run:

* Load testing
* Stress testing
* Failover testing
* Chaos testing
* Database failover
* Redis failover
* Identity node failure
* Federation failure

---

## PHASE 17 — PRODUCTION READINESS

Produce:

* Deployment runbook
* Incident runbook
* Key rotation runbook
* Secret rotation runbook
* Backup runbook
* Restore runbook
* DR runbook
* Federation recovery runbook
* Security incident procedure

Production is not considered ready until all validation gates pass.

---

# 114. REQUIRED OUTPUT FOR EACH IMPLEMENTATION STEP

For every phase, do not simply generate code.

Return:

## 1. Goal

Explain exactly what is being built.

## 2. Architecture

Explain components and responsibilities.

## 3. Security Considerations

Identify threats and mitigations.

## 4. Data Model

Provide all entities and relationships.

## 5. APIs

Provide all required endpoints.

## 6. Backend Implementation

Provide complete production-ready code.

## 7. Frontend Implementation

Where the phase includes UI, provide complete production-ready frontend code.

## 8. Configuration

Provide environment configuration.

## 9. Infrastructure

Provide infrastructure requirements.

## 10. Tests

Provide unit, integration, security and E2E tests.

## 11. Validation

Provide commands and procedures to prove the implementation works.

## 12. Completion Checklist

Explicitly state what has been completed and what remains.

---

# 115. CODE QUALITY RULES

All code must be:

* Production-ready
* Strongly typed
* Secure
* Testable
* Modular
* Maintainable
* Documented where needed
* Asynchronous where appropriate
* Free of placeholder logic
* Free of TODO-based security controls
* Free of fake implementations

Do NOT provide:

```text
// TODO implement later
```

for core security functions.

---

# 116. DATABASE MIGRATION RULE

All database changes must be versioned through migrations.

Never manually modify the production database schema.

---

# 117. ZERO-DOWNTIME REQUIREMENT

Architecture must support zero-downtime or minimal-downtime deployment.

Use:

* Backward-compatible database migrations
* Rolling deployments
* Versioned APIs
* Key overlap
* Credential overlap
* Graceful shutdown
* Readiness probes

---

# 118. SECURITY FAILURE RULE

Security-related failures must fail closed unless a specifically documented availability policy says otherwise.

Example:

If authorization policy cannot be evaluated:

```text
DENY
```

Do not silently allow access.

---

# 119. ERROR HANDLING

Never expose sensitive internal information.

Use consistent structured errors.

For APIs use standards-compatible problem responses where appropriate.

Errors must not expose:

* Stack traces
* SQL
* Secrets
* Tokens
* Internal paths
* Key material

---

# 120. FINAL EXPECTATION

When all phases are completed, the resulting platform must function as a centralized enterprise identity system capable of providing:

```text
Authentication
SSO
OAuth
OpenID Connect
SAML Federation
SCIM Provisioning
Passkeys
MFA
Adaptive Authentication
Session Management
Device Management
RBAC
ABAC
Central Policy Enforcement
Identity Federation
Multi-Tenant Identity
Service Accounts
Privileged Access
Audit
Risk Monitoring
Security Alerts
High Availability
Disaster Recovery
Enterprise Administration
User Self-Service
Developer Integration
```

It must be appropriate for real production deployment in sensitive enterprise environments.

---

# 121. MOST IMPORTANT IMPLEMENTATION RULE

Do not sacrifice security for development convenience.

If there is a conflict between:

```text
Easy implementation
```

and:

```text
Correct secure architecture
```

choose the secure architecture.

However, avoid unnecessary complexity that provides no measurable security, scalability, maintainability, or operational benefit.

---

# 122. AGENT EXECUTION RULE

You must treat this document as a **master specification and implementation runbook**.

Do NOT attempt to generate the entire platform in one response.

Instead:

1. Read and understand the complete specification.
2. Maintain a project progress checklist.
3. Execute one phase at a time.
4. Do not skip phases.
5. Do not silently remove requirements.
6. Do not simplify security controls without explicit approval.
7. Validate every phase before proceeding.
8. Record architectural decisions.
9. Record database changes.
10. Record security decisions.
11. Maintain backward compatibility where required.
12. Preserve already completed and validated functionality.
13. Never redesign completed infrastructure without a demonstrated technical reason.
14. Explicitly report any conflicts between requirements.
15. Prefer standards and proven security practices over custom implementations.

At the start of every phase, state:

```text
CURRENT PHASE:
COMPLETED DEPENDENCIES:
OBJECTIVE:
FILES/MODULES THAT WILL CHANGE:
SECURITY CONSIDERATIONS:
VALIDATION PLAN:
```

At the end of every phase, state:

```text
IMPLEMENTED:
TESTED:
SECURITY VALIDATED:
KNOWN LIMITATIONS:
REMAINING WORK:
NEXT PHASE:
```

A phase is not considered complete simply because the application compiles.

A phase is complete only when:

```text
Architecture is correct
+
Code is implemented
+
Tests pass
+
Security controls are validated
+
Integration works
+
Observability works
+
Documentation is updated
```

The final objective is not to produce a demo.

The final objective is to build a **production-grade Enterprise Identity, SSO and Access Management Platform capable of becoming the central authentication and authorization foundation for an entire ecosystem of enterprise applications.**
