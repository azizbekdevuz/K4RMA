"""Read the complete implementation for source-based SwordWave checks."""

def read_wave_visual(main):
    parts = (
        main,
        main.with_name("KarmaSwordWaveAnimation.Sockets.cs"),
        main.with_name("KarmaSwordWaveEnergyPool.cs"),
        main.with_name("KarmaSwordWaveEnergyPool.Charge.cs"),
        main.with_name("KarmaSwordWaveEnergyPool.Drawing.cs"),
    )
    return "\n".join(path.read_text(encoding="utf-8-sig") for path in parts)


def read_sw05_energy(main):
    parts = (main, *sorted(main.parent.glob(f"{main.stem}.*.cs")))
    return "\n".join(path.read_text(encoding="utf-8-sig") for path in parts)
