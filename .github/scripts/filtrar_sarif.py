"""Quita del SARIF de CodeQL los resultados en código generado por el compilador (obj/).

Esos archivos los generan el SDK de .NET, los generadores de ASP.NET Core y xUnit
durante la compilación; no son código del proyecto y no se pueden corregir aquí.
Solo se filtran rutas que contienen un segmento obj/; todo lo demás se sube intacto.
"""

import json
import sys
from pathlib import Path


def es_generado(resultado: dict) -> bool:
    for ubicacion in resultado.get("locations", []):
        uri = ubicacion.get("physicalLocation", {}).get("artifactLocation", {}).get("uri", "")
        partes = uri.replace("\\", "/").split("/")
        if "obj" in partes:
            return True
    return False


def main(carpeta: str) -> None:
    archivos = list(Path(carpeta).glob("*.sarif"))
    if not archivos:
        sys.exit(f"No hay archivos SARIF en {carpeta}.")
    for archivo in archivos:
        sarif = json.loads(archivo.read_text(encoding="utf-8"))
        for corrida in sarif.get("runs", []):
            resultados = corrida.get("results", [])
            conservados = [r for r in resultados if not es_generado(r)]
            print(f"{archivo.name}: {len(resultados) - len(conservados)} resultados en obj/ omitidos, {len(conservados)} conservados.")
            corrida["results"] = conservados
        archivo.write_text(json.dumps(sarif), encoding="utf-8")


if __name__ == "__main__":
    main(sys.argv[1])
