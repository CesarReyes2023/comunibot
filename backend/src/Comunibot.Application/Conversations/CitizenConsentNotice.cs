using System.Security.Cryptography;
using System.Text;

namespace Comunibot.Application.Conversations;

public static class CitizenConsentNotice
{
    public const string Version = "local-test-2026-11-14";
    public const string Text = "PRUEBA LOCAL DE CONSENTIMIENTO — Comunibot. " +
        "Este entorno conserva tu identificador de WhatsApp y los mensajes recibidos en la bandeja técnica. " +
        "Con tu aceptación procesará los siguientes mensajes para orientación comunitaria, captura de reportes y revisión por operadores autorizados. " +
        "No compartas datos sensibles ni datos de terceros. No se envían solicitudes a instituciones. " +
        "No existe todavía eliminación automática; revocar detiene la captura futura, pero no borra el historial ni la bandeja técnica. " +
        "Escribe ACEPTO DATOS para aceptar esta prueba, RECHAZO DATOS para no continuar, o PRIVACIDAD para volver a ver este aviso. " +
        "Después puedes escribir REVOCO DATOS. Esta aceptación no autoriza envíos. " +
        "Solo datos ficticios: falta validar responsable, contacto, retención y aviso definitivo antes del piloto con ciudadanos.";
    public static string Hash => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Text)));
}
