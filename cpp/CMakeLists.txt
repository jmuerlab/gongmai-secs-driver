cmake_minimum_required(VERSION 3.16)
project(gongmai_secs_cpp LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)

# Override via -DSECS_ABI_INCLUDE_DIR=... -DSECS_ABI_LIB_DIR=...
set(SECS_ABI_INCLUDE_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../abi/include" CACHE PATH "Directory containing secs_driver.h")
set(SECS_ABI_LIB_DIR "${CMAKE_CURRENT_SOURCE_DIR}/../native" CACHE PATH "Directory containing libsecsdriver / secsdriver")

find_library(SECS_DRIVER_LIBRARY
    NAMES secsdriver secsdriver_x64 secsdriver_x86
    HINTS
        "${SECS_ABI_LIB_DIR}"
        "${SECS_ABI_LIB_DIR}/windows-amd64"
        "${SECS_ABI_LIB_DIR}/windows-386"
)

add_library(gongmai_secs_cpp INTERFACE)
target_include_directories(gongmai_secs_cpp INTERFACE
    "${CMAKE_CURRENT_SOURCE_DIR}/include"
    "${SECS_ABI_INCLUDE_DIR}"
)
target_compile_features(gongmai_secs_cpp INTERFACE cxx_std_17)

if(SECS_DRIVER_LIBRARY)
    target_link_libraries(gongmai_secs_cpp INTERFACE "${SECS_DRIVER_LIBRARY}")
endif()

option(GONGMAI_SECS_BUILD_EXAMPLES "Build C++17 example programs" ON)
option(GONGMAI_SECS_BUILD_TESTS "Build C++17 public verification tests" ON)

if(GONGMAI_SECS_BUILD_EXAMPLES AND SECS_DRIVER_LIBRARY)
    add_executable(basic_equipment examples/basic_equipment.cpp)
    target_link_libraries(basic_equipment PRIVATE gongmai_secs_cpp)
    if(MSVC)
        target_compile_options(basic_equipment PRIVATE /W4 /WX)
    else()
        target_compile_options(basic_equipment PRIVATE -Wall -Wextra -Werror)
    endif()
    if(UNIX)
        set_target_properties(basic_equipment PROPERTIES BUILD_RPATH "${SECS_ABI_LIB_DIR}")
    endif()
endif()

if(GONGMAI_SECS_BUILD_TESTS AND SECS_DRIVER_LIBRARY)
    add_executable(test_cpp_public tests/test_cpp_public.cpp)
    target_link_libraries(test_cpp_public PRIVATE gongmai_secs_cpp)
    if(MSVC)
        target_compile_options(test_cpp_public PRIVATE /W4 /WX)
    else()
        target_compile_options(test_cpp_public PRIVATE -Wall -Wextra -Werror)
    endif()
    if(UNIX)
        set_target_properties(test_cpp_public PROPERTIES BUILD_RPATH "${SECS_ABI_LIB_DIR}")
    endif()
endif()
