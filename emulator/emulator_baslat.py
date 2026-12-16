"""
ELM327-emulator'ı istediğin arıza kodlarıyla başlatır.

Kurulum (bir kere):
    pip install ELM327-emulator

Kullanım (bilgisayarda, telefonla aynı Wi-Fi ağında):
    python emulator_baslat.py --kayitli P0133,P0420 --bekleyen P0171

Ardından telefondaki uygulamada "Emülatör (TCP)" seçip bilgisayarın IP adresini
(Windows'ta `ipconfig` -> IPv4 Address) ve 35000 portunu gir.

Ağ yoksa / okul ağı cihazları ayırıyorsa Bluetooth ile (adaptör yerine bilgisayar):
    python emulator_baslat.py --kayitli P0133,P0420 --bekleyen P0171 --bluetooth
Telefonu Windows Bluetooth ayarlarından bilgisayarla eşleştir, uygulamada
"Bluetooth adaptör" seçip listeden bilgisayarın adını seç.

Emülatör açılınca "CMD>" istemi gelir; çıkmak için `quit` yaz ya da Ctrl+C.
"""

import argparse
import sys

import elm.elm as elm_core
import elm.obd_message as obd_message
from elm.interpreter import main as elm_main

# Windows düzeltmesi: istemci (telefondaki uygulama) aniden kapanınca Windows
# ConnectionResetError yerine ConnectionAbortedError (WinError 10053) verir. Emülatör
# yalnızca ilkini "istemci gitti" sayıyor; ikincisinde aynı hatayı sonsuz döngüde
# yazıp bir daha bağlantı kabul etmiyor. except ifadesi bu adı çalışma anında modülde
# aradığı için ortak üst sınıfla değiştirmek ikisini de yakalatır.
elm_core.ConnectionResetError = ConnectionError

GROUPS = {"P": 0, "C": 1, "B": 2, "U": 3}


def dtc_to_hex(code: str) -> str:
    """'P0133' -> '0133', 'U0100' -> 'C100' (SAE J2012 iki bayt kodlaması)."""
    code = code.strip().upper()
    if (len(code) != 5 or code[0] not in GROUPS or code[1] not in "0123"
            or any(c not in "0123456789ABCDEF" for c in code[2:])):
        raise ValueError(f"Geçersiz arıza kodu: {code!r} (ör. P0133)")
    first = (GROUPS[code[0]] << 6) | (int(code[1], 16) << 4) | int(code[2], 16)
    return f"{first:02X}{code[3:5]}"


def parse_list(text: str) -> list:
    return [dtc_to_hex(c) for c in text.split(",") if c.strip()] if text else []


def run() -> None:
    parser = argparse.ArgumentParser(description="ELM327 emülatörünü arıza kodlarıyla başlatır")
    parser.add_argument("--kayitli", default="", help="Kayıtlı kodlar (mod 03), ör. P0133,P0420")
    parser.add_argument("--bekleyen", default="", help="Bekleyen kodlar (mod 07), ör. P0171")
    parser.add_argument("--port", default="35000", help="TCP portu (varsayılan 35000)")
    parser.add_argument("--arayuz", default="0.0.0.0",
                        help="Dinlenecek adres. 0.0.0.0 = ağdaki telefon bağlanabilir")
    parser.add_argument("--bluetooth", nargs="?", const="ELM327", default=None, metavar="AD",
                        help="TCP yerine bilgisayarın Bluetooth'unda SPP sunucusu aç "
                             "(varsayılan ad ELM327). Telefon önce bilgisayarla eşleştirilmeli.")
    args = parser.parse_args()

    obd_message.DTC_STORED[:] = parse_list(args.kayitli)
    obd_message.DTC_PENDING[:] = parse_list(args.bekleyen)
    print(f"Kayıtlı kodlar : {args.kayitli or '(yok)'} -> {obd_message.DTC_STORED}")
    print(f"Bekleyen kodlar: {args.bekleyen or '(yok)'} -> {obd_message.DTC_PENDING}")
    if args.bluetooth:
        print(f"Bluetooth SPP sunucusu '{args.bluetooth}' adıyla açılıyor (senaryo: car)")
        sys.argv = [sys.argv[0], "-w", args.bluetooth, "-s", "car"]
    else:
        print(f"TCP {args.arayuz}:{args.port} üzerinde dinleniyor (senaryo: car)")
        sys.argv = [sys.argv[0], "-n", args.port, "-i", args.arayuz, "-s", "car"]
    elm_main()


if __name__ == "__main__":
    run()
