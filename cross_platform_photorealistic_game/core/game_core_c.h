#pragma once
#include <stdint.h>
#ifdef __cplusplus
extern "C" {
#endif

typedef struct GameCoreHandle GameCoreHandle;

typedef struct GameCorePlayerState {
    double x;
    double y;
    double z;
    double yaw;
    double velocity_x;
    double velocity_y;
    double velocity_z;
    int32_t grounded;
} GameCorePlayerState;

int gamecore_presentation_box_count(void);
int gamecore_presentation_box(int index, char* name, int name_capacity,
                              double* center_size, int values_capacity);
int gamecore_player_state(GameCoreHandle* handle, GameCorePlayerState* out_state);
int gamecore_interactable_state(GameCoreHandle* handle, uint32_t id, int32_t* activated);

#ifdef __cplusplus
}
#endif
