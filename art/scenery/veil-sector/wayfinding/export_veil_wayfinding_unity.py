"""Bake the Veil ridge plates and fly-over guides."""

from pathlib import Path
import sys

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parents[1]))
from veil_modular_paint import export

if __name__ == "__main__":
    export("Wayfinding", __file__)
