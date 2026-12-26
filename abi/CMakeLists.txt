cmake_minimum_required(VERSION 3.16)
project(gongmai_secs_abi LANGUAGES C)

set(CMAKE_C_STANDARD 99)
set(CMAKE_C_STANDARD_REQUIRED ON)

set(SECS_ABI_LIB_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../native" CACHE PATH "Directory containing libsecsdriver / secsdriver")

find_library(SECS_DRIVER_LIBRARY
    NAMES secsdriver secsdriver_x64 secsdriver_x86
    HINTS
        "${SECS_ABI_LIB_DIR}"
        "${SECS_ABI_LIB_DIR}/windows-amd64"
        "${SECS_ABI_LIB_DIR}/windows-386"
)

add_library(gongmai_secs_abi INTERFACE)
target_include_directories(gongmai_secs_abi INTERFACE "${CMAKE_CURRENT_SOURCE_DIR}/include")
if(SECS_DRIVER_LIBRARY)
    target_link_libraries(gongmai_secs_abi INTERFACE "${SECS_DRIVER_LIBRARY}")
endif()

option(GONGMAI_SECS_BUILD_C_EXAMPLES "Build C99 example program" ON)
if(GONGMAI_SECS_BUILD_C_EXAMPLES AND SECS_DRIVER_LIBRARY)
    add_executable(c_basic_equipment examples/basic_equipment.c)
    target_link_libraries(c_basic_equipment PRIVATE gongmai_secs_abi)
    if(MSVC)
        target_compile_options(c_basic_equipment PRIVATE /W4 /WX)
    else()
        target_compile_options(c_basic_equipment PRIVATE -Wall -Wextra -Werror)
    endif()
    if(UNIX)
        target_link_options(c_basic_equipment PRIVATE)
        set_target_properties(c_basic_equipment PROPERTIES BUILD_RPATH "${SECS_ABI_LIB_DIR}")
    endif()
endif()
