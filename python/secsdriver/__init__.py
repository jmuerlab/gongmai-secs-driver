"""Official Python 3 SDK for the Gongmai SECS/GEM Driver C ABI v1."""

from ._native import (
    SECS_ABI_VERSION,
    CommState,
    ControlState,
    ErrorCode,
    LicenseEvent,
    ProcessState,
    SecsFormat,
    load_library,
)
from .driver import DriverStates, InitOptions, SecsCallbacks, SecsDriver, SecsError
from .item import SecsItem

__all__ = [
    "SECS_ABI_VERSION",
    "CommState",
    "ControlState",
    "DriverStates",
    "ErrorCode",
    "InitOptions",
    "LicenseEvent",
    "ProcessState",
    "SecsCallbacks",
    "SecsDriver",
    "SecsError",
    "SecsFormat",
    "SecsItem",
    "load_library",
]

__version__ = "1.0.0"
