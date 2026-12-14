using CorteLimpio.Domain.Comun;

namespace CorteLimpio.Domain.Conversacion;

public static class ErroresConversacion
{
    public static Error ImagenInvalida(string idCarga) => new(
        "IMAGEN_INVALIDA",
        $"La imagen {idCarga} no existe, ya se usó, expiró o no es una imagen JPEG, PNG o WebP válida de hasta 2000 px por lado.",
        TipoError.Validacion);

    public static Error ConversacionLlena => new(
        "CONVERSACION_LLENA",
        $"La cotización ya tiene {ReglasConversacion.MaximoTurnos} turnos de conversación. Edita las partidas directamente.",
        TipoError.Conflicto);

    public static Error CambiosInvalidos(string detalle) => new("CAMBIOS_INVALIDOS", detalle, TipoError.Validacion);
}
