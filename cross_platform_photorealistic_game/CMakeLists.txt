cmake_minimum_required(VERSION 3.20)
project(cross_platform_photorealistic_game LANGUAGES CXX)
set(CMAKE_CXX_STANDARD 14)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_CXX_EXTENSIONS OFF)
add_library(game_core STATIC core/game_core.cpp)
target_include_directories(game_core PUBLIC core)
add_executable(core_contract_tests tests/core_contract_tests.cpp)
target_link_libraries(core_contract_tests PRIVATE game_core)
enable_testing()
add_test(NAME core_contract_tests COMMAND core_contract_tests)
add_executable(deterministic_replay_tests tests/deterministic_replay_tests.cpp)
target_link_libraries(deterministic_replay_tests PRIVATE game_core)
add_test(NAME deterministic_replay_tests COMMAND deterministic_replay_tests)
add_executable(simulation_benchmark tests/simulation_benchmark.cpp)
target_link_libraries(simulation_benchmark PRIVATE game_core)
add_executable(world_slice_runner tests/world_slice_runner.cpp)
target_link_libraries(world_slice_runner PRIVATE game_core)
add_executable(core_c_api_contract_tests core/game_core.cpp adapters/unity/native/game_core_c.cpp tests/core_c_api_contract_tests.cpp)
target_include_directories(core_c_api_contract_tests PRIVATE core)
add_test(NAME core_c_api_contract_tests COMMAND core_c_api_contract_tests)

# Execute the exact exported C ABI used by Unity, including traversal and persistence.
add_executable(c_api_world_slice_runner core/game_core.cpp adapters/unity/native/game_core_c.cpp tests/c_api_world_slice_runner.cpp)
target_include_directories(c_api_world_slice_runner PRIVATE core)
add_test(NAME c_api_world_slice_runner COMMAND c_api_world_slice_runner)

# Export the authoritative workshop visual layout for a portable glTF asset.
add_executable(presentation_layout_dump tests/presentation_layout_dump.cpp)
target_link_libraries(presentation_layout_dump PRIVATE game_core)

find_package(Python3 COMPONENTS Interpreter QUIET)
if(Python3_Interpreter_FOUND)
  add_test(NAME workshop_glb_native_roundtrip
           COMMAND "${Python3_EXECUTABLE}" "${CMAKE_CURRENT_SOURCE_DIR}/tests/workshop_glb_native_roundtrip_runner.py"
                   --layout-dump "$<TARGET_FILE:presentation_layout_dump>")
endif()

# Genuine interactive, text-only playable harness over the shared game world.
add_executable(portable_game_cli tools/portable_game_cli.cpp)
target_link_libraries(portable_game_cli PRIVATE game_core)
if(Python3_Interpreter_FOUND)
  add_test(NAME portable_game_cli_integration
           COMMAND "${Python3_EXECUTABLE}" "${CMAKE_CURRENT_SOURCE_DIR}/tests/portable_game_cli_integration_runner.py"
                   --cli "$<TARGET_FILE:portable_game_cli>")
endif()
if(Python3_Interpreter_FOUND)
  add_test(NAME portable_game_frame_parity
           COMMAND "${Python3_EXECUTABLE}" "${CMAKE_CURRENT_SOURCE_DIR}/tests/portable_game_frame_parity_runner.py"
                   --cli "$<TARGET_FILE:portable_game_cli>")
endif()
