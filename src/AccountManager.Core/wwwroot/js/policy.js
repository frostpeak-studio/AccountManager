function escapePolicyHtml(value) {
  return String(value ?? '')
    .replaceAll('&', '&amp;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;')
    .replaceAll('"', '&quot;')
    .replaceAll("'", '&#39;');
}

const POLICY_DOCS = {
  "en-US": {
    "updatedLabel": "Last Updated:",
    "effectiveLabel": "Effective Date:",
    "operatorLabel": "Operator:",
    "dateText": "December 10, 2026",
    "lead": "Welcome to <strong>FrostPeak Account</strong> (the \"Service\"). Before creating an account, signing in, or using the Service, please read and understand this Privacy Policy and User Agreement (collectively, the \"Terms\"). By agreeing to these Terms, registering, signing in, or continuing to use the Service, you acknowledge that you have read, understood, and accepted these Terms.",
    "part1Title": "Part I: Privacy Policy",
    "part1Lead": "",
    "part1Sections": [
      {
        "heading": "1. Information We Collect",
        "paragraphs": [
          "We collect only the personal information strictly necessary for account management, authentication, and security:"
        ],
        "list": [
          "<strong>Account Identifiers &amp; Profile:</strong> Username, email address, unique user ID, name (first, middle, last), date of birth (used for age confirmation), gender, and preferred language.",
          "<strong>Authentication &amp; Security Credentials:</strong> Irreversibly encrypted password records, registered passkeys (WebAuthn public keys, credential IDs, labels, and usage counters), authenticator (TOTP) secrets, 2-Step Verification settings, and one-time email verification code status.",
          "<strong>Sessions &amp; Security Activity:</strong> Login session identifiers, device type, browser User-Agent, source IP address, and recent security activity logs (sign-in, sign-out, password changes, security settings updates, and OAuth authorizations), retained for <strong>30 days</strong>. Ordinary profile updates (such as name or birthday changes) are not recorded in security activity logs.",
          "<strong>Strictly Necessary Cookies &amp; Local Storage:</strong> Used solely to maintain your sign-in session, remember language preferences, support login verification flows, and cache application assets—never for cross-site advertising or tracking."
        ]
      },
      {
        "heading": "2. How We Use Information",
        "paragraphs": [
          "Your information is used strictly to register your account, verify age and identity, secure sign-ins and sensitive account operations, issue authorized OAuth/OIDC tokens upon your consent, and deliver verification or security emails."
        ]
      },
      {
        "heading": "3. Sharing &amp; Disclosure",
        "paragraphs": [
          "We do <strong>not</strong> sell your personal data. Information is shared only when: (a) you explicitly authorize an application during OAuth/OIDC sign-in; (b) necessary to deliver verification emails via configured mail infrastructure; or (c) required by valid legal process."
        ]
      },
      {
        "heading": "4. Retention &amp; Security Protection",
        "paragraphs": [
          "4.1 Core profile data is kept while your account remains active. Recent security activity logs are automatically purged after <strong>30 days</strong>, and verification codes or temporary step-up tokens expire shortly after issuance.",
          "4.2 We safeguard your data with irreversible password encryption, HTTPS transport security, WebAuthn asymmetric cryptography, HttpOnly session cookies, and single-use sensitive-operation verification tokens."
        ]
      },
      {
        "heading": "5. Your Rights",
        "paragraphs": [
          "You can view and edit your profile under <strong>Personal info</strong>, manage passkeys, authenticator settings, passwords, and active device sessions under <strong>Security &amp; sign-in</strong>, and permanently delete your account under <strong>Information control &rarr; Delete account</strong>."
        ]
      },
      {
        "heading": "6. Minors",
        "paragraphs": [
          "FrostPeak Account requires registrants to be at least <strong>18 years old</strong> (or have guardian confirmation where permitted). If we discover an account registered in violation of minor protection rules, we will promptly remove it upon notice."
        ]
      },
      {
        "heading": "7. Contact Us",
        "paragraphs": [
          "If you have any questions about these Terms or your personal data, please contact:"
        ],
        "list": [
          "<strong>Operator:</strong> FrostPeak Studio",
          "<strong>Contact Email:</strong> contact@frostpeak.studio",
          "<strong>Official Website:</strong> frostpeak.studio"
        ]
      }
    ],
    "part2Title": "Part II: User Agreement (Terms of Service)",
    "part2Lead": "",
    "part2Sections": [
      {
        "heading": "1. Scope of Service",
        "paragraphs": [
          "1.1 Provided by <strong>FrostPeak Studio</strong> (\"we\" or \"us\"), the Service offers unified account registration, authentication, security management, and single sign-on (SSO) authorization based on OAuth 2.0 / OpenID Connect (OIDC).",
          "1.2 These Terms apply whenever you access FrostPeak Account through a browser or client, including when signing in to first-party or authorized external applications."
        ]
      },
      {
        "heading": "2. Eligibility &amp; Registration",
        "paragraphs": [
          "2.1 <strong>Minimum Age:</strong> You must be at least <strong>18 years old</strong> (or the age of full legal capacity in your jurisdiction) to register and use the Service. If you are under 18, you must obtain consent from your parent or legal guardian or refrain from registering.",
          "2.2 <strong>Accuracy &amp; Conduct:</strong> You must provide a truthful, valid email address and accurate profile information, and may not impersonate others, register abusive usernames, or create accounts automatically in bulk."
        ]
      },
      {
        "heading": "3. Account Security &amp; Acceptable Use",
        "paragraphs": [
          "3.1 <strong>Credential Protection:</strong> You are responsible for safeguarding your password, email verification codes, authenticator app (TOTP), and passkeys. Actions confirmed using your valid credentials are deemed authorized by you.",
          "3.2 <strong>Security Features:</strong> We provide 2-Step Verification, passkeys, active device session management, and additional identity verification for sensitive actions. If you suspect unauthorized access, change your password and sign out unknown devices immediately.",
          "3.3 <strong>Prohibited Activities:</strong> You agree not to:"
        ],
        "list": [
          "Attempt to bypass, probe, or disrupt authentication controls, permissions, or rate limits;",
          "Access, scrape, or tamper with another user's data or system APIs without authorization;",
          "Use the Service or authorized sign-in flows to distribute unlawful content, conduct fraud, or infringe the rights of others."
        ]
      },
      {
        "heading": "4. Third-Party &amp; External Application Authorization",
        "paragraphs": [
          "4.1 When using FrostPeak Account to sign in to another application, we clearly present the requesting application's name and scope and issue authorization tokens only after your explicit confirmation.",
          "4.2 External applications are independently responsible for their own data handling, business content, and service quality. Please review their policies carefully before authorizing access."
        ]
      },
      {
        "heading": "5. Service Changes, Suspension &amp; Account Deletion",
        "paragraphs": [
          "5.1 We may update, enhance, or temporarily suspend parts of the Service for maintenance or security hardening.",
          "5.2 If you materially violate these Terms or applicable law, we may restrict features, revoke active sessions, or suspend/terminate your account.",
          "5.3 <strong>Permanent Deletion:</strong> You may permanently delete your account at any time under <strong>Information control &rarr; Delete account</strong>. <strong>Once deleted, your profile, credentials, and associated account records cannot be recovered.</strong>"
        ]
      },
      {
        "heading": "6. Disclaimers &amp; Limitation of Liability",
        "paragraphs": [
          "6.1 To the maximum extent permitted by law, we are not liable for losses caused by force majeure, network failures, user device security compromises, or third-party applications.",
          "6.2 Except as required by mandatory law, the Service is provided on an \"as is\" and \"as available\" basis without warranties of uninterrupted availability."
        ]
      },
      {
        "heading": "7. Updates &amp; Governing Law",
        "paragraphs": [
          "7.1 We may revise these Terms as our services or legal requirements evolve and publish the latest version on <code>/policy</code>.",
          "7.2 These Terms are governed by the applicable laws of the jurisdiction where FrostPeak Studio is established. Disputes should first be resolved through friendly consultation, and if unresolved, submitted to a competent court at FrostPeak Studio's location."
        ]
      }
    ]
  },
  "es-ES": {
    "updatedLabel": "Última actualización:",
    "effectiveLabel": "Fecha de entrada en vigor:",
    "operatorLabel": "Operador:",
    "dateText": "10 de diciembre de 2026",
    "lead": "Bienvenido a <strong>FrostPeak Account</strong> (el «Servicio»). Antes de crear una cuenta, iniciar sesión o usar el Servicio, lee atentamente este Política de Privacidad y Acuerdo de Usuario (en conjunto, los «Términos»). Al aceptar, registrarte o continuar usando el Servicio, confirmas haber leído y aceptado estos Términos.",
    "part1Title": "Parte I: Política de Privacidad",
    "part1Lead": "",
    "part1Sections": [
      {
        "heading": "1. Información que Recopilamos",
        "paragraphs": [
          "Recopilamos únicamente los datos estrictamente necesarios para cuenta, autenticación y seguridad:"
        ],
        "list": [
          "<strong>Identificadores y perfil:</strong> Usuario, correo electrónico, ID único, nombre completo, fecha de nacimiento, género e idioma preferido.",
          "<strong>Credenciales de seguridad:</strong> Contraseña cifrada de forma irreversible, llaves de acceso WebAuthn, secreto TOTP, estado 2FA y códigos temporales.",
          "<strong>Sesiones y actividad de seguridad:</strong> Sesiones, tipo de dispositivo, User-Agent, IP y registro de seguridad (conservado <strong>30 días</strong>; los cambios básicos de nombre o cumpleaños no se registran en este historial).",
          "<strong>Cookies y almacenamiento local esenciales:</strong> Exclusivamente para mantener sesión, idioma y caché de la aplicación; nunca para publicidad o rastreo."
        ]
      },
      {
        "heading": "2. Uso de la Información",
        "paragraphs": [
          "Usamos tus datos para registrar la cuenta, verificar identidad y edad, proteger accesos, emitir tokens autorizados y enviar correos de seguridad o verificación."
        ]
      },
      {
        "heading": "3. Compartición",
        "paragraphs": [
          "<strong>No</strong> vendemos datos personales. Solo compartimos información al autorizar tú una app OAuth/OIDC, al enviar correos mediante el servidor SMTP configurado o por requerimiento legal válido."
        ]
      },
      {
        "heading": "4. Conservación y Protección",
        "paragraphs": [
          "4.1 Los datos básicos se conservan mientras la cuenta exista; los registros de seguridad expiran a los <strong>30 días</strong>.",
          "4.2 Aplicamos cifrado irreversible de contraseñas, HTTPS, WebAuthn, cookies HttpOnly y tokens de verificación de un solo uso."
        ]
      },
      {
        "heading": "5. Tus Derechos",
        "paragraphs": [
          "Puedes editar tus datos en <strong>Información personal</strong>, gestionar credenciales y dispositivos en <strong>Seguridad e inicio de sesión</strong> y eliminar tu cuenta en <strong>Control de información</strong>."
        ]
      },
      {
        "heading": "6. Menores",
        "paragraphs": [
          "Servicio dirigido a mayores de <strong>18 años</strong> (o con autorización de tutor cuando corresponda)."
        ]
      },
      {
        "heading": "7. Contacto",
        "paragraphs": [
          "Para consultas sobre estos Términos o tus datos:"
        ],
        "list": [
          "<strong>Operador:</strong> FrostPeak Studio",
          "<strong>Correo de contacto:</strong> contact@frostpeak.studio",
          "<strong>Sitio web oficial:</strong> frostpeak.studio"
        ]
      }
    ],
    "part2Title": "Parte II: Acuerdo de Usuario",
    "part2Lead": "",
    "part2Sections": [
      {
        "heading": "1. Alcance del Servicio",
        "paragraphs": [
          "1.1 Proporcionado por <strong>FrostPeak Studio</strong> («nosotros»), el Servicio ofrece registro unificado, autenticación, gestión de seguridad y autorización de inicio de sesión único (SSO) basada en OAuth 2.0 / OpenID Connect (OIDC).",
          "1.2 Estos Términos se aplican siempre que accedas a FrostPeak Account mediante navegador o cliente, incluido el acceso a aplicaciones propias o externas autorizadas."
        ]
      },
      {
        "heading": "2. Elegibilidad y Registro",
        "paragraphs": [
          "2.1 <strong>Edad mínima:</strong> Debes tener al menos <strong>18 años</strong> (o mayoría de edad legal en tu jurisdicción). Si eres menor de 18, necesitas autorización de tu madre, padre o tutor legal.",
          "2.2 <strong>Veracidad:</strong> Debes facilitar un correo válido y datos reales, sin suplantar identidades ni crear cuentas de forma masiva automatizada."
        ]
      },
      {
        "heading": "3. Seguridad y Uso Aceptable",
        "paragraphs": [
          "3.1 Eres responsable de custodiar tu contraseña, códigos de correo, aplicación autenticadora (TOTP) y llaves de acceso.",
          "3.2 Ofrecemos verificación en 2 pasos, llaves de acceso, gestión de sesiones y verificación adicional para acciones sensibles.",
          "3.3 <strong>Actividades prohibidas:</strong> No debes:"
        ],
        "list": [
          "Intentar eludir o alterar los controles de autenticación, permisos o límites de frecuencia;",
          "Acceder o manipular datos de otros usuarios o API del sistema sin autorización;",
          "Usar el Servicio para actividades ilícitas, fraude o infracción de derechos."
        ]
      },
      {
        "heading": "4. Autorización de Aplicaciones Externas",
        "paragraphs": [
          "4.1 Al iniciar sesión en otra aplicación mostraremos claramente su nombre y emitiremos tokens únicamente tras tu confirmación expresa.",
          "4.2 Cada aplicación externa es responsable de su propio tratamiento de datos y calidad de servicio."
        ]
      },
      {
        "heading": "5. Cambios y Eliminación de Cuenta",
        "paragraphs": [
          "5.1 Podemos actualizar o suspender temporalmente el Servicio por mantenimiento o seguridad.",
          "5.2 Ante incumplimientos graves podemos suspender o cerrar la cuenta.",
          "5.3 <strong>Eliminación permanente:</strong> Puedes eliminar tu cuenta en <strong>Control de información &rarr; Eliminar cuenta</strong>. Esta acción es irreversible."
        ]
      },
      {
        "heading": "6. Limitación de Responsabilidad",
        "paragraphs": [
          "6.1 En la medida permitida por la ley, no respondemos por fallos de fuerza mayor, red o seguridad del dispositivo del usuario.",
          "6.2 El Servicio se ofrece «tal cual» y «según disponibilidad»."
        ]
      },
      {
        "heading": "7. Actualizaciones y Ley Aplicable",
        "paragraphs": [
          "7.1 Publicaremos cualquier modificación vigente en <code>/policy</code>.",
          "7.2 Estos Términos se rigen por las leyes aplicables en la sede de FrostPeak Studio."
        ]
      }
    ]
  },
  "de-DE": {
    "updatedLabel": "Zuletzt aktualisiert:",
    "effectiveLabel": "Gültig ab:",
    "operatorLabel": "Betreiber:",
    "dateText": "10. Dezember 2026",
    "lead": "Willkommen bei <strong>FrostPeak Account</strong> (dem „Dienst“). Bitte lesen Sie vor der Registrierung oder Nutzung diese Datenschutzerklärung und Nutzungsbedingungen (zusammen die „Bedingungen“) sorgfältig durch. Mit Ihrer Zustimmung oder Nutzung akzeptieren Sie diese Bedingungen.",
    "part1Title": "Teil I: Datenschutzerklärung",
    "part1Lead": "",
    "part1Sections": [
      {
        "heading": "1. Erhobene Daten",
        "paragraphs": [
          "Wir verarbeiten nur die für Kontoführung, Anmeldung und Sicherheit erforderlichen Daten:"
        ],
        "list": [
          "<strong>Konto &amp; Profil:</strong> Benutzername, E-Mail-Adresse, Benutzer-ID, Name, Geburtsdatum, Geschlecht und bevorzugte Sprache.",
          "<strong>Sicherheitsdaten:</strong> Unumkehrbar verschlüsseltes Passwort, WebAuthn-Passkeys, TOTP-Geheimnis, 2FA-Status und Einmalcodes.",
          "<strong>Sitzungen &amp; Sicherheitsprotokolle:</strong> Sitzungs-ID, Gerätetyp, User-Agent, IP-Adresse und Sicherheitsaktivitäten (Aufbewahrung: <strong>30 Tage</strong>; normale Profiländerungen werden dort nicht protokolliert).",
          "<strong>Notwendige Cookies &amp; lokaler Speicher:</strong> Ausschließlich für Anmeldung, Spracheinstellung und Asset-Caching – kein Tracking."
        ]
      },
      {
        "heading": "2. Verwendungszweck",
        "paragraphs": [
          "Ausschließlich zur Registrierung, Alters- und Identitätsprüfung, Absicherung sensibler Vorgänge, OAuth/OIDC-Token-Ausgabe nach Ihrer Zustimmung und zum Versand von Sicherheits-E-Mails."
        ]
      },
      {
        "heading": "3. Weitergabe",
        "paragraphs": [
          "Wir verkaufen <strong>keine</strong> personenbezogenen Daten. Eine Weitergabe erfolgt nur bei Ihrer OAuth-Freigabe, zum E-Mail-Versand oder aufgrund gesetzlicher Verpflichtung."
        ]
      },
      {
        "heading": "4. Speicherdauer &amp; Schutz",
        "paragraphs": [
          "4.1 Basisdaten bleiben bis zur Kontolöschung gespeichert; Sicherheitsprotokolle werden nach <strong>30 Tagen</strong> gelöscht.",
          "4.2 Schutz durch Passwort-Hashing, HTTPS, asymmetrische WebAuthn-Kryptografie, HttpOnly-Cookies und Einmal-Tokens."
        ]
      },
      {
        "heading": "5. Ihre Rechte",
        "paragraphs": [
          "Sie können Profildaten unter <strong>Persönliche Daten</strong>, Sicherheitseinstellungen unter <strong>Sicherheit &amp; Anmeldung</strong> und die Kontolöschung unter <strong>Informationskontrolle</strong> verwalten."
        ]
      },
      {
        "heading": "6. Minderjährige",
        "paragraphs": [
          "Das Angebot richtet sich grundsätzlich an Personen ab <strong>18 Jahren</strong>."
        ]
      },
      {
        "heading": "7. Kontakt",
        "paragraphs": [
          "Bei Fragen zu diesen Bedingungen oder Ihren Daten:"
        ],
        "list": [
          "<strong>Betreiber:</strong> FrostPeak Studio",
          "<strong>Kontakt-E-Mail:</strong> contact@frostpeak.studio",
          "<strong>Website:</strong> frostpeak.studio"
        ]
      }
    ],
    "part2Title": "Teil II: Nutzungsbedingungen",
    "part2Lead": "",
    "part2Sections": [
      {
        "heading": "1. Leistungsumfang",
        "paragraphs": [
          "1.1 Bereitgestellt von <strong>FrostPeak Studio</strong> („wir“), bietet der Dienst einheitliche Kontoregistrierung, Authentifizierung, Sicherheitsverwaltung sowie Single Sign-On (SSO) über OAuth 2.0 / OpenID Connect (OIDC).",
          "1.2 Diese Bedingungen gelten bei jedem Zugriff über Browser oder Client, einschließlich der Anmeldung bei autorisierten Anwendungen."
        ]
      },
      {
        "heading": "2. Voraussetzungen &amp; Registrierung",
        "paragraphs": [
          "2.1 <strong>Mindestalter:</strong> Sie müssen mindestens <strong>18 Jahre</strong> alt sein (oder das gesetzliche Volljährigkeitsalter erreicht haben). Minderjährige benötigen die Zustimmung eines Erziehungsberechtigten.",
          "2.2 <strong>Richtigkeit:</strong> Geben Sie eine gültige E-Mail-Adresse und korrekte Profildaten an; automatisierte Massenregistrierungen oder Identitätstäuschung sind untersagt."
        ]
      },
      {
        "heading": "3. Kontosicherheit &amp; Zulässige Nutzung",
        "paragraphs": [
          "3.1 Sie sind für den Schutz Ihres Passworts, Ihrer E-Mail-Codes, Ihrer Authenticator-App (TOTP) und Ihrer Passkeys verantwortlich.",
          "3.2 Wir bieten 2-Schritt-Bestätigung, Passkeys, Geräteverwaltung und zusätzliche Verifizierung für sensible Aktionen.",
          "3.3 <strong>Verbotene Handlungen:</strong> Untersagt sind insbesondere:"
        ],
        "list": [
          "Umgehung oder Störung von Authentifizierung, Berechtigungen oder Ratenbegrenzungen;",
          "Unbefugter Zugriff auf fremde Kontodaten oder System-APIs;",
          "Nutzung des Dienstes für rechtswidrige Inhalte, Betrug oder Rechtsverletzungen."
        ]
      },
      {
        "heading": "4. Autorisierung externer Anwendungen",
        "paragraphs": [
          "4.1 Vor Weitergabe von Anmelde-Token zeigen wir den Anwendungsnamen klar an und warten auf Ihre ausdrückliche Bestätigung.",
          "4.2 Externe Anwendungen sind eigenständig für ihre Datenverarbeitung verantwortlich."
        ]
      },
      {
        "heading": "5. Änderungen &amp; Kontolöschung",
        "paragraphs": [
          "5.1 Wartungen oder Sicherheitsanpassungen können vorübergehende Unterbrechungen erfordern.",
          "5.2 Bei erheblichen Verstößen können wir den Zugang einschränken oder beenden.",
          "5.3 <strong>Dauerhafte Löschung:</strong> Unter <strong>Informationskontrolle &rarr; Konto löschen</strong> können Sie Ihr Konto unwiderruflich löschen."
        ]
      },
      {
        "heading": "6. Haftungsausschluss",
        "paragraphs": [
          "6.1 Im gesetzlich zulässigen Umfang haften wir nicht für höhere Gewalt, Netzausfälle oder kompromittierte Endgeräte.",
          "6.2 Der Dienst wird „wie besehen“ und „nach Verfügbarkeit“ bereitgestellt."
        ]
      },
      {
        "heading": "7. Änderungen &amp; Anwendbares Recht",
        "paragraphs": [
          "7.1 Aktuelle Fassungen werden unter <code>/policy</code> veröffentlicht.",
          "7.2 Es gilt das am Sitz von FrostPeak Studio anwendbare Recht."
        ]
      }
    ]
  },
  "fr-FR": {
    "updatedLabel": "Dernière mise à jour :",
    "effectiveLabel": "Date d'entrée en vigueur :",
    "operatorLabel": "Éditeur :",
    "dateText": "10 décembre 2026",
    "lead": "Bienvenue sur <strong>FrostPeak Account</strong> (le « Service »). Avant de créer un compte ou d'utiliser le Service, veuillez lire attentivement ces Conditions d'utilisation et cette Politique de confidentialité. En acceptant ou en utilisant le Service, vous acceptez d'être lié par ces dispositions.",
    "part1Title": "Partie I : Politique de confidentialité",
    "part1Lead": "",
    "part1Sections": [
      {
        "heading": "1. Données collectées",
        "paragraphs": [
          "Nous collectons uniquement les données strictement nécessaires à la gestion du compte et à la sécurité :"
        ],
        "list": [
          "<strong>Identifiants et profil :</strong> Nom d’utilisateur, e-mail, identifiant unique, nom complet, date de naissance, genre et langue préférée.",
          "<strong>Justificatifs de sécurité :</strong> Mot de passe haché de manière irréversible, clés WebAuthn, secret TOTP, statut 2FA et codes temporaires.",
          "<strong>Sessions et journaux de sécurité :</strong> Identifiant de session, type d’appareil, User-Agent, adresse IP et activité de sécurité (conservée <strong>30 jours</strong> ; les modifications simples du nom ou de la date de naissance ne sont pas journalisées ici).",
          "<strong>Cookies et stockage local strictement nécessaires :</strong> Uniquement pour maintenir la session, la langue et le cache applicatif — aucun suivi publicitaire."
        ]
      },
      {
        "heading": "2. Utilisation des données",
        "paragraphs": [
          "Vos données servent uniquement à l’inscription, la vérification d’âge et d’identité, la protection des opérations sensibles, l’émission de jetons OAuth/OIDC autorisés et l’envoi d’e-mails de sécurité."
        ]
      },
      {
        "heading": "3. Partage",
        "paragraphs": [
          "Nous ne <strong>vendons jamais</strong> vos données. Le partage se limite aux applications que vous autorisez, à l’envoi technique d’e-mails et aux obligations légales."
        ]
      },
      {
        "heading": "4. Conservation et protection",
        "paragraphs": [
          "4.1 Les données du profil sont conservées tant que le compte est actif ; les journaux de sécurité expirent après <strong>30 jours</strong>.",
          "4.2 Protection par hachage irréversible, HTTPS, cryptographie WebAuthn, cookies HttpOnly et jetons à usage unique."
        ]
      },
      {
        "heading": "5. Vos droits",
        "paragraphs": [
          "Gérez votre profil sous <strong>Infos personnelles</strong>, votre sécurité sous <strong>Sécurité et connexion</strong> et supprimez votre compte sous <strong>Contrôle des données</strong>."
        ]
      },
      {
        "heading": "6. Mineurs",
        "paragraphs": [
          "Service destiné aux personnes d’au moins <strong>18 ans</strong> (ou avec consentement parental si applicable)."
        ]
      },
      {
        "heading": "7. Contact",
        "paragraphs": [
          "Pour toute question :"
        ],
        "list": [
          "<strong>Éditeur :</strong> FrostPeak Studio",
          "<strong>E-mail :</strong> contact@frostpeak.studio",
          "<strong>Site officiel :</strong> frostpeak.studio"
        ]
      }
    ],
    "part2Title": "Partie II : Conditions d'utilisation",
    "part2Lead": "",
    "part2Sections": [
      {
        "heading": "1. Objet du Service",
        "paragraphs": [
          "1.1 Fourni par <strong>FrostPeak Studio</strong> (« nous »), le Service propose la gestion unifiée de comptes, l’authentification, la sécurité et l’authentification unique (SSO) via OAuth 2.0 / OpenID Connect (OIDC).",
          "1.2 Ces conditions s’appliquent à tout accès depuis un navigateur ou un client, y compris lors de la connexion à des applications autorisées."
        ]
      },
      {
        "heading": "2. Éligibilité et inscription",
        "paragraphs": [
          "2.1 <strong>Âge minimum :</strong> Vous devez avoir au moins <strong>18 ans</strong> (ou la majorité légale dans votre juridiction). Sinon, le consentement de votre représentant légal est requis.",
          "2.2 <strong>Exactitude :</strong> Fournissez une adresse e-mail valide et des données exactes, sans usurpation ni création automatisée en masse."
        ]
      },
      {
        "heading": "3. Sécurité et usage acceptable",
        "paragraphs": [
          "3.1 Vous êtes responsable de la confidentialité de votre mot de passe, codes par e-mail, authentificateur (TOTP) et clés d’accès.",
          "3.2 Nous mettons à disposition la validation en 2 étapes, les clés d’accès, la gestion des appareils et la revérification pour les opérations sensibles.",
          "3.3 <strong>Interdictions :</strong> Il est interdit de :"
        ],
        "list": [
          "Tenter de contourner ou perturber les contrôles d’authentification ou limites de débit ;",
          "Accéder ou altérer sans autorisation les données d’autres utilisateurs ou les API ;",
          "Utiliser le Service à des fins illicites ou frauduleuses."
        ]
      },
      {
        "heading": "4. Autorisation d’applications tierces",
        "paragraphs": [
          "4.1 Le nom de l’application et l’accès demandé sont affichés clairement avant toute émission de jeton.",
          "4.2 Chaque application tierce reste seule responsable de ses propres traitements et services."
        ]
      },
      {
        "heading": "5. Modifications et suppression",
        "paragraphs": [
          "5.1 Le Service peut être mis à jour ou temporairement suspendu pour maintenance ou sécurité.",
          "5.2 En cas de violation grave, le compte peut être restreint ou résilié.",
          "5.3 <strong>Suppression définitive :</strong> Vous pouvez supprimer votre compte via <strong>Contrôle des données &rarr; Supprimer le compte</strong>. Cette suppression est irréversible."
        ]
      },
      {
        "heading": "6. Responsabilité",
        "paragraphs": [
          "6.1 Dans la limite autorisée par la loi, nous ne répondons pas des pannes réseau, cas de force majeure ou compromission de votre appareil.",
          "6.2 Le Service est fourni « en l’état » selon disponibilité."
        ]
      },
      {
        "heading": "7. Mises à jour et droit applicable",
        "paragraphs": [
          "7.1 La version à jour est publiée sur <code>/policy</code>.",
          "7.2 Les présentes conditions sont régies par le droit du lieu d’établissement de FrostPeak Studio."
        ]
      }
    ]
  },
  "ru-RU": {
    "updatedLabel": "Дата обновления:",
    "effectiveLabel": "Дата вступления в силу:",
    "operatorLabel": "Оператор:",
    "dateText": "10 декабря 2026 г.",
    "lead": "Добро пожаловать в <strong>FrostPeak Account</strong> («Сервис»). Перед регистрацией или использованием Сервиса внимательно прочтите Политику конфиденциальности и Пользовательское соглашение («Условия»). Нажимая «Я согласен» или используя Сервис, вы принимаете эти Условия.",
    "part1Title": "Часть I: Политика конфиденциальности",
    "part1Lead": "",
    "part1Sections": [
      {
        "heading": "1. Собираемые данные",
        "paragraphs": [
          "Мы собираем только сведения, строго необходимые для работы аккаунта и защиты безопасности:"
        ],
        "list": [
          "<strong>Идентификаторы и профиль:</strong> Имя пользователя, email, ID аккаунта, полное имя, дата рождения, пол и предпочитаемый язык.",
          "<strong>Учётные и защитные данные:</strong> Необратимо зашифрованный пароль, публичные ключи WebAuthn, секрет TOTP, статус 2FA и коды подтверждения.",
          "<strong>Сессии и журнал безопасности:</strong> Идентификаторы сессий, тип устройства, User-Agent, IP-адрес и события безопасности (хранятся <strong>30 дней</strong>; обычные изменения имени или даты рождения в этот журнал не записываются).",
          "<strong>Необходимые Cookie и локальное хранилище:</strong> Только для поддержки входа, выбора языка и кэширования ресурсов — без рекламного отслеживания."
        ]
      },
      {
        "heading": "2. Цели обработки",
        "paragraphs": [
          "Данные используются для регистрации, проверки возраста и личности, защиты входа и критических операций, выдачи авторизованных токенов и отправки писем безопасности."
        ]
      },
      {
        "heading": "3. Передача данных",
        "paragraphs": [
          "Мы <strong>не продаём</strong> персональные данные. Передача возможна только при вашей явной авторизации OAuth/OIDC, через почтовый шлюз для отправки кодов либо по законному требованию госорганов."
        ]
      },
      {
        "heading": "4. Хранение и защита",
        "paragraphs": [
          "4.1 Базовые данные хранятся пока активен аккаунт; журнал безопасности автоматически удаляется через <strong>30 дней</strong>.",
          "4.2 Используются необратимое шифрование паролей, HTTPS, асимметричная криптография WebAuthn, HttpOnly-cookie и одноразовые токены проверки."
        ]
      },
      {
        "heading": "5. Ваши права",
        "paragraphs": [
          "Вы можете изменять данные в разделе <strong>Личные данные</strong>, управлять ключами и устройствами в <strong>Безопасность и вход</strong> и полностью удалить аккаунт в <strong>Управление данными</strong>."
        ]
      },
      {
        "heading": "6. Несовершеннолетние",
        "paragraphs": [
          "Сервис предназначен для лиц старше <strong>18 лет</strong> (или при подтверждённом согласии опекунов)."
        ]
      },
      {
        "heading": "7. Контакты",
        "paragraphs": [
          "По всем вопросам:"
        ],
        "list": [
          "<strong>Оператор:</strong> FrostPeak Studio",
          "<strong>Email:</strong> contact@frostpeak.studio",
          "<strong>Официальный сайт:</strong> frostpeak.studio"
        ]
      }
    ],
    "part2Title": "Часть II: Пользовательское соглашение",
    "part2Lead": "",
    "part2Sections": [
      {
        "heading": "1. Описание сервиса",
        "paragraphs": [
          "1.1 Предоставляемый <strong>FrostPeak Studio</strong> («мы»), Сервис обеспечивает единую регистрацию, аутентификацию, управление безопасностью и единый вход (SSO) на базе OAuth 2.0 / OpenID Connect (OIDC).",
          "1.2 Условия применяются при любом обращении к FrostPeak Account через браузер или клиентское приложение."
        ]
      },
      {
        "heading": "2. Требования к пользователям",
        "paragraphs": [
          "2.1 <strong>Возраст:</strong> Регистрация разрешена лицам от <strong>18 лет</strong> (или при согласии законного представителя).",
          "2.2 <strong>Достоверность:</strong> Необходимо указывать действующий email и корректные данные, без массовой автоматической регистрации или выдачи себя за других лиц."
        ]
      },
      {
        "heading": "3. Безопасность и правила использования",
        "paragraphs": [
          "3.1 Вы несёте ответственность за сохранность пароля, кодов подтверждения, аутентификатора (TOTP) и ключей доступа.",
          "3.2 Сервис предоставляет 2FA, ключи доступа, управление сессиями и дополнительную проверку личности для критических действий.",
          "3.3 <strong>Запрещается:</strong>"
        ],
        "list": [
          "Пытаться обходить или нарушать работу аутентификации, прав доступа и ограничений частоты запросов;",
          "Получать несанкционированный доступ к чужим данным или системным API;",
          "Использовать Сервис для незаконной деятельности или мошенничества."
        ]
      },
      {
        "heading": "4. Авторизация сторонних приложений",
        "paragraphs": [
          "4.1 При входе в стороннее приложение отображается его название, а токены выдаются только после вашего явного подтверждения.",
          "4.2 Сторонние приложения самостоятельно отвечают за обработку данных и качество своих услуг."
        ]
      },
      {
        "heading": "5. Изменение сервиса и удаление аккаунта",
        "paragraphs": [
          "5.1 Мы можем обновлять сервис или временно приостанавливать его для обслуживания.",
          "5.2 При грубом нарушении Условий доступ может быть ограничен или прекращён.",
          "5.3 <strong>Безвозвратное удаление:</strong> Вы можете удалить аккаунт в разделе <strong>Управление данными &rarr; Удалить аккаунт</strong>. Восстановление невозможно."
        ]
      },
      {
        "heading": "6. Ограничение ответственности",
        "paragraphs": [
          "6.1 В пределах, допустимых законом, мы не отвечаем за сбои сетей, форс-мажор или компрометацию устройства пользователя.",
          "6.2 Сервис предоставляется «как есть» и «по мере доступности»."
        ]
      },
      {
        "heading": "7. Обновления и применимое право",
        "paragraphs": [
          "7.1 Актуальная редакция публикуется на странице <code>/policy</code>.",
          "7.2 Настоящие Условия регулируются законодательством места учреждения FrostPeak Studio."
        ]
      }
    ]
  },
  "zh-CN": {
    "updatedLabel": "更新日期：",
    "effectiveLabel": "生效日期：",
    "operatorLabel": "运营主体：",
    "dateText": "2026年12月10日",
    "lead": "欢迎使用 <strong>FrostPeak Account</strong>（以下简称“本服务”）。在注册、登录或使用本服务前，请您仔细阅读并充分理解本《隐私政策与用户协议》（以下合称“本条款”）。当您点击“我同意”、注册账号、登录或继续使用本服务时，即表示您已阅读、理解并同意受本条款约束。",
    "part1Title": "第一部分：隐私政策",
    "part1Lead": "我们深知个人信息对您的重要性，并严格按照合法、正当、必要和诚信原则处理您的个人信息。",
    "part1Sections": [
      {
        "heading": "1. 我们收集和处理的个人信息",
        "paragraphs": [
          "在您使用 FrostPeak Account 过程中，我们仅在实现账号管理与安全防护所必需的范围内收集以下信息："
        ],
        "list": [
          "<strong>账号注册与基础资料：</strong>用户名、电子邮箱地址、账户唯一识别码（User ID）、姓名（名、中间名、姓）、出生日期（用于年龄确认与基础资料展示）、性别、界面偏好语言。",
          "<strong>身份认证与安全凭据：</strong>经不可逆加密处理的密码信息；您主动绑定的通行密钥（Passkey / WebAuthn 公钥、凭据 ID、设备名称与使用计数）；身份验证器（TOTP）密钥、两步验证开关状态以及发送至您邮箱的一次性验证码校验状态。",
          "<strong>安全日志与会话数据：</strong>登录会话标识、设备类型、浏览器 User-Agent 及来源 IP 地址；近期安全性活动记录（包括登录、下线、密码变更、安全凭据管理与授权登录事件），<strong>默认保留 30 天</strong>（普通资料如姓名或生日修改不计入安全性活动记录）。",
          "<strong>Cookie 与本地存储：</strong>我们仅使用严格必要的认证 Cookie 与浏览器本地存储/缓存（例如维持登录态、记住界面语言、保障登录确认流程及静态资源缓存），不用于跨站点广告追踪或个性化营销画像。"
        ]
      },
      {
        "heading": "2. 我们如何使用您的信息",
        "paragraphs": [
          "我们收集您的信息仅用于完成账号注册、年龄合规核验与日常登录认证；保障账号安全（多因素认证、设备下线、安全审计与敏感操作二次身份核验）；在您明确确认后向授权应用传递必要的基础标识信息；以及向您的注册邮箱发送验证码与重要安全通知。"
        ]
      },
      {
        "heading": "3. 信息的共享、转让与公开披露",
        "paragraphs": [
          "我们<strong>不会</strong>出售您的个人信息，也不会将其提供给无关第三方用于商业营销，仅在以下情形下分享或披露：（a）在单点登录页面经您明确确认授权后向目标应用返回约定字段；（b）为发送验证邮件或保障服务运行而使用配置合规的邮件基础设施；（c）响应法律法规或司法、行政机关的合法强制要求。"
        ]
      },
      {
        "heading": "4. 信息的存储期限与安全保护",
        "paragraphs": [
          "4.1 <strong>存储期限：</strong>您的账号基础资料将在账号存续期间持续保存；近期安全性活动日志仅保留 <strong>30 天</strong>，超期后系统将自动清理；邮箱验证码与临时核验令牌均在短期过期后自动失效。",
          "4.2 <strong>安全措施：</strong>我们采用密码不可逆加密存储、HTTPS 传输加密、WebAuthn 非对称密钥认证、HttpOnly 会话凭据及敏感操作令牌一次性校验等技术手段防止数据泄露或未授权访问。"
        ]
      },
      {
        "heading": "5. 您的权利",
        "paragraphs": [
          "您可直接在账号页面行使以下权利：在“个人信息”查看和修改姓名、用户名、性别、出生日期与绑定邮箱；在“安全性与登录”管理登录设备、通行密钥、身份验证器及修改密码；或在“信息控制 &rarr; 删除账户”永久删除您的账号及对应关联数据（一经删除不可恢复）。"
        ]
      },
      {
        "heading": "6. 未成年人保护",
        "paragraphs": [
          "本服务原则上面向年满 <strong>18 周岁</strong>的用户提供，未满 18 周岁用户需确认监护人知晓后方可继续使用。若您发现有未成年人未经允许注册了本服务，请通过下方联系方式通知我们，我们将核实并及时处理或删除相关信息。"
        ]
      },
      {
        "heading": "7. 联系我们",
        "paragraphs": [
          "如果您对本《用户协议与隐私政策》有任何疑问、建议，或需要就账号与数据权利与我们联系，请通过以下方式联络："
        ],
        "list": [
          "<strong>运营主体：</strong>FrostPeak Studio",
          "<strong>联系邮箱：</strong>contact@frostpeak.studio",
          "<strong>官方网站：</strong>frostpeak.studio"
        ]
      }
    ],
    "part2Title": "第二部分：用户协议",
    "part2Lead": "",
    "part2Sections": [
      {
        "heading": "1. 服务说明与适用范围",
        "paragraphs": [
          "1.1 本服务由 <strong>FrostPeak Studio</strong>（以下简称“我们”）提供，为您提供统一的账号注册、身份认证、安全管理以及基于 OAuth 2.0 / OpenID Connect（OIDC）的单点登录（SSO）授权服务。",
          "1.2 本条款适用于您通过浏览器或其他客户端访问 FrostPeak Account 门户（包括使用本账号登录关联应用或经您授权的第三方应用）的全部过程。"
        ]
      },
      {
        "heading": "2. 资格与账号注册",
        "paragraphs": [
          "2.1 <strong>年龄要求：</strong>您需年满 <strong>18 周岁</strong>（或达到您所在司法管辖区规定的完全民事行为能力年龄）方可注册及使用本服务。若您未满 18 周岁，请在监护人知晓并同意的情况下操作，或停止注册本服务。",
          "2.2 <strong>真实与合规义务：</strong>注册及更新资料时，您应提供真实、准确且有效的电子邮箱及相关必要信息，不得冒用他人身份、使用恶意或侵权的用户名，亦不得以自动化脚本批量注册账号。"
        ]
      },
      {
        "heading": "3. 账号安全与使用规范",
        "paragraphs": [
          "3.1 <strong>凭证保管：</strong>您应妥善保管账号密码、邮箱验证码、身份验证器（TOTP）及通行密钥（Passkey）等认证凭据。通过您有效认证凭据完成的操作或授权，原则上视为您的本人操作。",
          "3.2 <strong>安全功能：</strong>我们提供两步验证、通行密钥管理、登录设备管理及敏感操作二次身份核验机制。如发现账号存在未授权登录或异常活动，您应及时修改密码、撤销异常设备会话或通过本条款载明的方式联系我们。",
          "3.3 <strong>禁止行为：</strong>您在使用本服务过程中不得从事以下行为："
        ],
        "list": [
          "破坏、绕过或探测本服务的身份认证、权限控制及防刷机制；",
          "未经授权访问、抓取、篡改他人账号数据或系统接口；",
          "利用本服务或授权登录通道传播违法内容、实施欺诈或侵害他人合法权益。"
        ]
      },
      {
        "heading": "4. 第三方或外部应用授权（单点登录）",
        "paragraphs": [
          "4.1 当您使用 FrostPeak Account 登录其他应用时，系统会向您明确展示请求访问的应用名称，并在您主动确认“登录/授权”后向该应用颁发授权凭据或基础身份令牌。",
          "4.2 外部应用或服务对其自身向您收集的数据、业务内容及服务质量独立承担责任。请您在授权前仔细判断相关应用的安全性与隐私规则。"
        ]
      },
      {
        "heading": "5. 服务变更、中止与账号注销",
        "paragraphs": [
          "5.1 <strong>变更与维护：</strong>我们可能基于系统升级、安全加固或业务调整对本服务的功能进行优化、变更或临时维护。",
          "5.2 <strong>违规处置：</strong>若您严重违反本条款或相关法律法规，我们有权视情节采取限制功能、强制下线、暂停或终止向您提供账号服务的措施。",
          "5.3 <strong>主动注销：</strong>您可随时在账号页面“信息控制 &rarr; 删除账户”中提交注销申请。<strong>账号一经永久删除，与该账号关联的身份资料、凭据及数据将无法恢复</strong>，请您在操作前自行妥善备份关联应用中的重要信息。"
        ]
      },
      {
        "heading": "6. 免责与责任限制",
        "paragraphs": [
          "6.1 在适用法律允许的最大范围内，因不可抗力、基础通信网络故障、您自身设备安全问题或第三方应用原因导致的损失，我们在法律允许范围内不承担连带责任。",
          "6.2 除法律另有强制性规定外，本服务按“现状”和“可用”状态提供，我们对服务不间断运行或绝对无故障不作明示或默示保证。"
        ]
      },
      {
        "heading": "7. 协议修订与法律适用",
        "paragraphs": [
          "7.1 我们有权根据业务或法规变化更新本条款，并在 <code>/policy</code> 页面公示最新版本。若条款发生重大变更，我们将通过页面提示或邮件等合理方式通知您。",
          "7.2 本条款的订立、执行与解释适用中华人民共和国法律。如发生争议，双方应友好协商解决；协商不成的，任何一方可向 FrostPeak Studio 所在地有管辖权的人民法院提起诉讼。"
        ]
      }
    ]
  },
  "zh-TW": {
    "updatedLabel": "更新日期：",
    "effectiveLabel": "生效日期：",
    "operatorLabel": "營運主體：",
    "dateText": "2026年12月10日",
    "lead": "歡迎使用 <strong>FrostPeak Account</strong>（以下簡稱「本服務」）。在註冊、登入或使用本服務前，請仔細閱讀並理解本《隱私權政策與使用者條款》（以下合稱「本條款」）。當您點擊「我同意」、註冊帳號或繼續使用本服務時，即表示您同意受本條款約束。",
    "part1Title": "第一部分：隱私權政策",
    "part1Lead": "我們重視您的個人資料保護，僅於帳號管理與安全防護之必要範圍內蒐集並處理資訊。",
    "part1Sections": [
      {
        "heading": "1. 蒐集的個人資訊",
        "paragraphs": [
          "本服務僅蒐集必要範圍內之資料："
        ],
        "list": [
          "<strong>基本資料：</strong>使用者名稱、電子郵件、帳號 ID、姓名、出生日期、性別及偏好語言。",
          "<strong>安全憑證：</strong>經不可逆加密之密碼、WebAuthn 通行金鑰公鑰與識別碼、TOTP 金鑰、兩步驟驗證狀態與一次性驗證碼狀態。",
          "<strong>安全日誌與工作階段：</strong>工作階段識別碼、裝置類型、User-Agent、來源 IP 及近期安全活動紀錄（保留 <strong>30 天</strong>；姓名或生日等一般資料修改不列入安全日誌）。",
          "<strong>必要 Cookie 與本機儲存：</strong>僅用於維持登入狀態、語言偏好及靜態資源快取，絕不用於廣告追蹤。"
        ]
      },
      {
        "heading": "2. 資訊使用方式",
        "paragraphs": [
          "用於帳號註冊、年齡與身份驗證、保護敏感操作、於您同意後核發 OAuth/OIDC 權杖及寄送驗證與安全通知郵件。"
        ]
      },
      {
        "heading": "3. 資訊分享與揭露",
        "paragraphs": [
          "我們<strong>不會</strong>販售個人資料，僅於您明確授權應用、寄送系統郵件或依法令強制要求時提供必要欄位。"
        ]
      },
      {
        "heading": "4. 保存期限與安全防護",
        "paragraphs": [
          "4.1 帳號資料於存續期間保留；安全活動日誌保存 <strong>30 天</strong>後自動清除。",
          "4.2 採用不可逆密碼雜湊、HTTPS 傳輸加密、WebAuthn 非對稱加密、HttpOnly 工作階段 Cookie 及一次性敏感操作驗證權杖。"
        ]
      },
      {
        "heading": "5. 您的權利",
        "paragraphs": [
          "您可於「個人資訊」編修資料，於「安全性與登入」管理裝置與憑證，並於「資訊控制」永久刪除帳戶。"
        ]
      },
      {
        "heading": "6. 未成年人保護",
        "paragraphs": [
          "本服務原則面向年滿 <strong>18 歲</strong>之使用者。"
        ]
      },
      {
        "heading": "7. 聯絡我們",
        "paragraphs": [
          "如有疑問或資料權利需求，請聯絡："
        ],
        "list": [
          "<strong>營運主體：</strong>FrostPeak Studio",
          "<strong>聯絡信箱：</strong>contact@frostpeak.studio",
          "<strong>官方網站：</strong>frostpeak.studio"
        ]
      }
    ],
    "part2Title": "第二部分：使用者條款",
    "part2Lead": "",
    "part2Sections": [
      {
        "heading": "1. 服務說明與適用範圍",
        "paragraphs": [
          "1.1 本服務由 <strong>FrostPeak Studio</strong>（以下簡稱「我們」）提供，涵蓋統一帳號註冊、身份驗證、安全管理及基於 OAuth 2.0 / OpenID Connect（OIDC）的單一登入（SSO）授權服務。",
          "1.2 本條款適用於您透過瀏覽器或用戶端存取 FrostPeak Account 門戶及授權外部應用登入之全部過程。"
        ]
      },
      {
        "heading": "2. 資格與帳號註冊",
        "paragraphs": [
          "2.1 <strong>年齡要求：</strong>您須年滿 <strong>18 歲</strong>（或達所屬法域完全行為能力年齡）；若未滿 18 歲，請經法定監護人同意後再註冊。",
          "2.2 <strong>真實義務：</strong>請提供真實有效的電子郵件與個人資料，不得冒用他人身份或以自動化腳本大量註冊。"
        ]
      },
      {
        "heading": "3. 帳號安全與使用規範",
        "paragraphs": [
          "3.1 您應妥善保管密碼、信箱驗證碼、驗證器（TOTP）與通行金鑰。",
          "3.2 我們提供兩步驟驗證、通行金鑰、裝置工作階段管理及敏感操作再次身份核驗機制。",
          "3.3 <strong>禁止行為：</strong>不得從事以下行為："
        ],
        "list": [
          "企圖繞過、探測或破壞身份驗證、權限控管或速率限制；",
          "未經授權存取、擷取或竄改他人帳號資料與系統介面；",
          "利用本服務散佈違法內容、從事詐欺或侵害他人權益。"
        ]
      },
      {
        "heading": "4. 第三方應用授權（單一登入）",
        "paragraphs": [
          "4.1 使用 FrostPeak Account 登入其他應用時，系統將明確顯示請求存取的應用名稱，並僅於您確認「登入」後核發授權憑證。",
          "4.2 外部應用對其自行蒐集的資料與服務內容獨立負責。"
        ]
      },
      {
        "heading": "5. 服務變更、中止與帳號刪除",
        "paragraphs": [
          "5.1 我們可能因系統升級、安全維護而調整或暫時中止部分功能。",
          "5.2 若嚴重違反本條款，我們有權限制、停權或終止帳號服務。",
          "5.3 <strong>永久刪除：</strong>您可隨時在「資訊控制 &rarr; 刪除帳戶」申請永久刪除，刪除後資料與憑證無法復原。"
        ]
      },
      {
        "heading": "6. 免責與責任限制",
        "paragraphs": [
          "6.1 於法律允許之最大範圍內，因不可抗力、基礎網路故障、用戶裝置安全問題或第三方應用所致損害，我們不負連帶責任。",
          "6.2 除強制法規定外，本服務依「現狀」及「可用」狀態提供。"
        ]
      },
      {
        "heading": "7. 條款修訂與準據法",
        "paragraphs": [
          "7.1 最新版本條款將公佈於 <code>/policy</code>。",
          "7.2 本條款依 FrostPeak Studio 所在地適用法律解釋與執行。"
        ]
      }
    ]
  },
  "ja-JP": {
    "updatedLabel": "最終更新日：",
    "effectiveLabel": "発効日：",
    "operatorLabel": "運営主体：",
    "dateText": "2026年12月10日",
    "lead": "<strong>FrostPeak Account</strong>（以下「本サービス」）をご利用いただきありがとうございます。アカウント作成またはご利用の前に、本プライバシーポリシーおよび利用規約（以下総称して「本規約」）をお読みください。「同意する」をクリック、登録、または継続利用することで本規約に同意したものとみなされます。",
    "part1Title": "第1部：プライバシーポリシー",
    "part1Lead": "",
    "part1Sections": [
      {
        "heading": "1. 収集する情報",
        "paragraphs": [
          "アカウント管理およびセキュリティ維持に必要な最小限の情報のみを収集します："
        ],
        "list": [
          "<strong>基本情報：</strong>ユーザー名、メールアドレス、ユーザー ID、氏名、生年月日、性別、優先言語。",
          "<strong>認証情報：</strong>不可逆暗号化されたパスワード、WebAuthn パスキー公開鍵・識別子、TOTP シークレット、2段階認証設定、使い捨て確認コード状態。",
          "<strong>セッション・セキュリティ履歴：</strong>セッション識別子、デバイス種別、User-Agent、IP アドレス、セキュリティアクティビティ（<strong>30日間保持</strong>。通常の氏名・生年月日変更は履歴に記録されません）。",
          "<strong>必須 Cookie・ローカルストレージ：</strong>ログイン維持、言語設定、静的アセットキャッシュのみに使用し、広告追跡には利用しません。"
        ]
      },
      {
        "heading": "2. 利用目的",
        "paragraphs": [
          "アカウント登録、年齢・本人確認、重要操作の保護、承認済み OAuth/OIDC トークンの発行、および認証・通知メールの送信にのみ利用します。"
        ]
      },
      {
        "heading": "3. 第三者提供",
        "paragraphs": [
          "個人データを販売することは<strong>一切ありません</strong>。連携アプリへの同意時、メール配信インフラ利用時、および法令上の要請がある場合に限られます。"
        ]
      },
      {
        "heading": "4. 保管期間と保護措置",
        "paragraphs": [
          "4.1 基本データはアカウント存続中に保管され、セキュリティ履歴は <strong>30日</strong>で自動削除されます。",
          "4.2 不可逆パスワード暗号化、HTTPS、WebAuthn 非対称暗号、HttpOnly Cookie、単回利用の本人確認トークンにより保護します。"
        ]
      },
      {
        "heading": "5. 利用者の権利",
        "paragraphs": [
          "「個人情報」でプロフィール編集、「セキュリティとログイン」で認証手段・デバイス管理、「情報管理」でアカウント完全削除を行えます。"
        ]
      },
      {
        "heading": "6. 未成年者の保護",
        "paragraphs": [
          "本サービスは原則として <strong>18歳以上</strong>を対象としています。"
        ]
      },
      {
        "heading": "7. お問い合わせ",
        "paragraphs": [
          "本規約や個人情報に関するお問い合わせ先："
        ],
        "list": [
          "<strong>運営主体：</strong>FrostPeak Studio",
          "<strong>連絡先メール：</strong>contact@frostpeak.studio",
          "<strong>公式サイト：</strong>frostpeak.studio"
        ]
      }
    ],
    "part2Title": "第2部：利用規約",
    "part2Lead": "",
    "part2Sections": [
      {
        "heading": "1. サービスの範囲",
        "paragraphs": [
          "1.1 <strong>FrostPeak Studio</strong>（以下「当社」）が提供する本サービスは、統合アカウント登録、認証、セキュリティ管理、および OAuth 2.0 / OpenID Connect（OIDC）に基づくシングルサインオン（SSO）認可を提供します。",
          "1.2 本規約はブラウザまたはクライアントを通じたすべての利用（連携アプリへのログインを含む）に適用されます。"
        ]
      },
      {
        "heading": "2. 利用資格と登録",
        "paragraphs": [
          "2.1 <strong>年齢要件：</strong><strong>18歳以上</strong>（または居住地域の成年年齢）である必要があります。18歳未満の場合は保護者の同意が必要です。",
          "2.2 <strong>正確性：</strong>有効なメールアドレスと正確な情報を入力し、なりすましや自動化された大量登録を行ってはなりません。"
        ]
      },
      {
        "heading": "3. アカウントの安全と禁止事項",
        "paragraphs": [
          "3.1 パスワード、メール確認コード、認証アプリ（TOTP）、およびパスキーはご自身の責任で管理してください。",
          "3.2 2段階認証、パスキー、デバイス管理、重要操作時の再認証機能を提供しています。",
          "3.3 <strong>禁止行為：</strong>以下の行為を禁止します。"
        ],
        "list": [
          "認証制御、権限、レート制限を回避または妨害する行為",
          "他者のデータやシステム API への不正アクセス・改ざん",
          "違法コンテンツの配布、詐欺、他者の権利侵害"
        ]
      },
      {
        "heading": "4. 外部アプリケーション連携",
        "paragraphs": [
          "4.1 外部アプリへのログイン時にはアプリ名を明示し、利用者の明示的な承認後にのみトークンを発行します。",
          "4.2 外部アプリ独自のデータ取扱いおよびサービス品質は各提供者が単独で責任を負います。"
        ]
      },
      {
        "heading": "5. 変更・停止・アカウント削除",
        "paragraphs": [
          "5.1 保守やセキュリティ強化のため、機能を更新または一時停止する場合があります。",
          "5.2 重大な規約違反があった場合、アクセス制限やアカウント停止を行うことがあります。",
          "5.3 <strong>完全削除：</strong><strong>情報管理 &rarr; アカウントを削除</strong>からいつでも完全削除でき、削除後の復元はできません。"
        ]
      },
      {
        "heading": "6. 免責事項",
        "paragraphs": [
          "6.1 法令上許容される範囲内で、不可抗力、通信障害、端末側の管理不備、外部アプリに起因する損害について責任を負いません。",
          "6.2 強行法規を除き、本サービスは「現状有姿」で提供されます。"
        ]
      },
      {
        "heading": "7. 改定と準拠法",
        "paragraphs": [
          "7.1 最新版は <code>/policy</code> に公開されます。",
          "7.2 本規約は FrostPeak Studio 所在地の適用法令に準拠します。"
        ]
      }
    ]
  },
  "ko-KR": {
    "updatedLabel": "최종 업데이트:",
    "effectiveLabel": "시행일:",
    "operatorLabel": "운영 주체:",
    "dateText": "2026년 12월 10일",
    "lead": "<strong>FrostPeak Account</strong>(이하 \"서비스\")를 이용해 주셔서 감사합니다. 계정을 생성하거나 서비스를 이용하기 전에 본 개인정보 처리방침 및 이용약관(총칭 \"약관\")을 주의 깊게 읽어주시기 바랍니다. 동의, 가입 또는 계속 이용 시 본 약관에 동의한 것으로 간주됩니다.",
    "part1Title": "제1부: 개인정보 처리방침",
    "part1Lead": "",
    "part1Sections": [
      {
        "heading": "1. 수집하는 개인정보",
        "paragraphs": [
          "계정 관리 및 보안 유지에 필수적인 최소한의 정보만 수집합니다:"
        ],
        "list": [
          "<strong>계정 및 프로필:</strong> 사용자 이름, 이메일 주소, 고유 ID, 성명, 생년월일, 성별, 선호 언어.",
          "<strong>인증 및 보안 자격:</strong> 비가역 암호화된 비밀번호, WebAuthn 패스키 공개 키 및 식별자, TOTP 비밀 키, 2단계 인증 상태, 일회용 인증 코드 상태.",
          "<strong>세션 및 보안 활동:</strong> 세션 ID, 기기 유형, User-Agent, IP 주소 및 최근 보안 활동 기록(<strong>30일간 보관</strong>, 일반 프로필 변경은 기록하지 않음).",
          "<strong>필수 쿠키 및 로컬 스토리지:</strong> 로그인 유지, 언어 설정 및 리소스 캐시에만 사용하며 광고 추적에 사용하지 않습니다."
        ]
      },
      {
        "heading": "2. 정보 이용 목적",
        "paragraphs": [
          "가입, 연령·본인 확인, 민감 작업 보호, 승인된 OAuth/OIDC 토큰 발급 및 보안/인증 메일 발송에만 사용됩니다."
        ]
      },
      {
        "heading": "3. 제3자 제공",
        "paragraphs": [
          "개인정보를 <strong>판매하지 않으며</strong>, 회원의 명시적 앱 승인, 메일 전송 인프라 이용 또는 적법한 법적 요청 시에만 제공됩니다."
        ]
      },
      {
        "heading": "4. 보관 기간 및 보호 조치",
        "paragraphs": [
          "4.1 프로필은 계정 유지 기간 동안 보관되며 보안 활동 로그는 <strong>30일</strong> 후 자동 삭제됩니다.",
          "4.2 비가역 비밀번호 암호화, HTTPS, WebAuthn 비대칭 암호화, HttpOnly 쿠키 및 일회성 확인 토큰으로 보호합니다."
        ]
      },
      {
        "heading": "5. 회원의 권리",
        "paragraphs": [
          "\"개인 정보\"에서 프로필 수정, \"보안 및 로그인\"에서 패스키·기기 관리, \"정보 제어\"에서 계정 영구 삭제를 직접 수행할 수 있습니다."
        ]
      },
      {
        "heading": "6. 미성년자 보호",
        "paragraphs": [
          "본 서비스는 원칙적으로 만 <strong>18세 이상</strong> 이용자를 대상으로 합니다."
        ]
      },
      {
        "heading": "7. 문의처",
        "paragraphs": [
          "약관 또는 개인정보 관련 문의:"
        ],
        "list": [
          "<strong>운영 주체:</strong> FrostPeak Studio",
          "<strong>이메일:</strong> contact@frostpeak.studio",
          "<strong>공식 웹사이트:</strong> frostpeak.studio"
        ]
      }
    ],
    "part2Title": "제2부: 이용약관",
    "part2Lead": "",
    "part2Sections": [
      {
        "heading": "1. 서비스 범위",
        "paragraphs": [
          "1.1 <strong>FrostPeak Studio</strong>(이하 \"당사\")가 제공하는 서비스는 통합 계정 등록, 인증, 보안 관리 및 OAuth 2.0 / OpenID Connect(OIDC) 기반 통합 로그인(SSO)을 지원합니다.",
          "1.2 본 약관은 브라우저 또는 클라이언트에서 FrostPeak Account 및 승인된 연동 앱에 접근하는 모든 과정에 적용됩니다."
        ]
      },
      {
        "heading": "2. 자격 및 계정 등록",
        "paragraphs": [
          "2.1 <strong>연령 요건:</strong> 만 <strong>18세 이상</strong>(또는 관할 법령상 성년)이어야 가입할 수 있으며, 미성년자는 법정대리인의 동의가 필요합니다.",
          "2.2 <strong>정확성 의무:</strong> 유효한 이메일과 정확한 정보를 입력해야 하며 타인 사칭 또는 자동화된 대량 가입은 금지됩니다."
        ]
      },
      {
        "heading": "3. 계정 보안 및 이용 수칙",
        "paragraphs": [
          "3.1 비밀번호, 이메일 코드, 인증 앱(TOTP) 및 패스키 보관 책임은 회원에게 있습니다.",
          "3.2 2단계 인증, 패스키, 기기 세션 관리 및 민감 작업 추가 본인 확인을 제공합니다.",
          "3.3 <strong>금지 행위:</strong> 다음 행위를 해서는 안 됩니다:"
        ],
        "list": [
          "인증 제어, 권한 또는 요청 속도 제한을 우회·방해하려는 시도",
          "타인의 계정 데이터나 시스템 API에 대한 무단 접근 및 변조",
          "불법 콘텐츠 유포, 사기 또는 타인의 권리 침해"
        ]
      },
      {
        "heading": "4. 외부 애플리케이션 승인",
        "paragraphs": [
          "4.1 외부 앱 로그인 시 요청 앱 이름을 명확히 표시하며 회원의 명시적 승인 후에만 토큰을 발급합니다.",
          "4.2 각 외부 앱은 자체 데이터 처리와 서비스 품질에 대해 독립적으로 책임을 집니다."
        ]
      },
      {
        "heading": "5. 변경·중단 및 계정 삭제",
        "paragraphs": [
          "5.1 유지보수 또는 보안 강화를 위해 서비스를 업데이트하거나 일시 중단할 수 있습니다.",
          "5.2 중대한 약관 위반 시 이용 제한 또는 계정 정지가 이루어질 수 있습니다.",
          "5.3 <strong>영구 삭제:</strong> 언제든지 <strong>정보 제어 &rarr; 계정 삭제</strong>에서 영구 삭제할 수 있으며 삭제 후 복구는 불가능합니다."
        ]
      },
      {
        "heading": "6. 면책 및 책임 제한",
        "paragraphs": [
          "6.1 법령이 허용하는 범위 내에서 불가항력, 네트워크 장애, 사용자 기기 보안 침해 또는 제3자 앱으로 인한 손해에 책임을 지지 않습니다.",
          "6.2 강행법규가 없는 한 서비스는 \"있는 그대로\" 제공됩니다."
        ]
      },
      {
        "heading": "7. 개정 및 준거법",
        "paragraphs": [
          "7.1 최신 약관은 <code>/policy</code>에 게시됩니다.",
          "7.2 본 약관은 FrostPeak Studio 소재지의 관련 법령을 준거법으로 합니다."
        ]
      }
    ]
  }
};

function renderPolicySection(section) {
  const paragraphs = (section.paragraphs || []).map((p) => `<p>${p}</p>`).join('');
  const list = Array.isArray(section.list) && section.list.length > 0
    ? `<ul>${section.list.map((item) => `<li>${item}</li>`).join('')}</ul>`
    : '';
  return `<h3>${section.heading}</h3>${paragraphs}${list}`;
}

function applyPolicyBrand(text, brandName) {
  if (!brandName || brandName === 'FrostPeak') {
    return text;
  }
  return String(text).replaceAll('FrostPeak', brandName);
}

function renderInlineMarkdown(escapedLine) {
  let html = escapedLine.replace(/`([^`]+)`/g, '<code>$1</code>');
  html = html.replace(/\[([^\]]+)\]\((https?:\/\/[^\s)]+|mailto:[^\s)]+|\/[^\s)]*)\)/g, '<a href="$2" target="_blank" rel="noopener noreferrer">$1</a>');
  html = html.replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>');
  html = html.replace(/(^|[^*])\*([^*]+)\*/g, '$1<em>$2</em>');
  return html;
}

export function renderPolicyMarkdown(markdown, brandName = 'FrostPeak') {
  const normalized = applyPolicyBrand(String(markdown ?? '').replaceAll('\r\n', '\n'), brandName);
  const lines = normalized.split('\n');
  const out = ['<div class="policy-doc">'];
  let inUl = false;
  let inOl = false;
  let inQuote = false;
  let paraLines = [];

  const flushPara = () => {
    if (paraLines.length === 0) return;
    out.push(`<p>${paraLines.map(renderInlineMarkdown).join('<br>')}</p>`);
    paraLines = [];
  };
  const closeLists = () => {
    if (inUl) { out.push('</ul>'); inUl = false; }
    if (inOl) { out.push('</ol>'); inOl = false; }
  };
  const closeQuote = () => {
    if (inQuote) { out.push('</blockquote>'); inQuote = false; }
  };

  for (const rawLine of lines) {
    const trimmed = rawLine.trim();
    if (!trimmed) {
      flushPara();
      closeLists();
      closeQuote();
      continue;
    }

    if (/^(-{3,}|\*{3,})$/.test(trimmed)) {
      flushPara();
      closeLists();
      closeQuote();
      out.push('<hr>');
      continue;
    }

    const headingMatch = /^(#{1,3})\s+(.+)$/.exec(trimmed);
    if (headingMatch) {
      flushPara();
      closeLists();
      closeQuote();
      const level = headingMatch[1].length;
      const cls = level === 2 ? ' class="policy-part-title"' : '';
      const tag = level === 1 ? 'h2' : level === 2 ? 'h2' : 'h3';
      out.push(`<${tag}${cls}>${renderInlineMarkdown(escapePolicyHtml(headingMatch[2]))}</${tag}>`);
      continue;
    }

    if (trimmed.startsWith('>')) {
      flushPara();
      closeLists();
      if (!inQuote) {
        out.push('<blockquote>');
        inQuote = true;
      }
      const quoteText = trimmed.slice(1).trim();
      out.push(`<p>${renderInlineMarkdown(escapePolicyHtml(quoteText))}</p>`);
      continue;
    }

    closeQuote();

    const ulMatch = /^[-*+]\s+(.+)$/.exec(trimmed);
    if (ulMatch) {
      flushPara();
      if (inOl) { out.push('</ol>'); inOl = false; }
      if (!inUl) { out.push('<ul>'); inUl = true; }
      out.push(`<li>${renderInlineMarkdown(escapePolicyHtml(ulMatch[1]))}</li>`);
      continue;
    }

    const olMatch = /^\d+\.\s+(.+)$/.exec(trimmed);
    if (olMatch) {
      flushPara();
      if (inUl) { out.push('</ul>'); inUl = false; }
      if (!inOl) { out.push('<ol>'); inOl = true; }
      out.push(`<li>${renderInlineMarkdown(escapePolicyHtml(olMatch[1]))}</li>`);
      continue;
    }

    closeLists();
    paraLines.push(escapePolicyHtml(trimmed));
  }

  flushPara();
  closeLists();
  closeQuote();
  out.push('</div>');
  return out.join('');
}

export function renderPolicyDocumentByLang(langCode, brandName = 'FrostPeak') {
  const doc = POLICY_DOCS[langCode] || POLICY_DOCS['en-US'];
  const html = `
    <div class="policy-doc">
      <div class="policy-meta">
        <div><strong>${escapePolicyHtml(doc.updatedLabel)}</strong> ${escapePolicyHtml(doc.dateText)}</div>
        <div><strong>${escapePolicyHtml(doc.effectiveLabel)}</strong> ${escapePolicyHtml(doc.dateText)}</div>
        <div><strong>${escapePolicyHtml(doc.operatorLabel)}</strong> FrostPeak Studio</div>
      </div>
      <p class="policy-lead">${doc.lead}</p>
      <h2 class="policy-part-title">${doc.part1Title}</h2>
      ${doc.part1Lead ? `<p class="policy-lead">${doc.part1Lead}</p>` : ''}
      ${doc.part1Sections.map(renderPolicySection).join('')}
      <h2 class="policy-part-title">${doc.part2Title}</h2>
      ${doc.part2Lead ? `<p class="policy-lead">${doc.part2Lead}</p>` : ''}
      ${doc.part2Sections.map(renderPolicySection).join('')}
    </div>
  `;
  return applyPolicyBrand(html, brandName);
}
