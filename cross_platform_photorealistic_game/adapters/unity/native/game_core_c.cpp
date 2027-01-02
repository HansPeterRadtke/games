#include "../../../core/game_core.hpp"
#include "../../../core/game_core_c.h"
#include <cstdint>
#include <cstring>
#if defined(_WIN32)
#define GAMECORE_API __declspec(dllexport)
#else
#define GAMECORE_API
#endif
extern "C" {
struct GameCoreHandle { gamecore::World* world; };
GAMECORE_API GameCoreHandle* gamecore_create() {
    auto* h = new GameCoreHandle{new gamecore::World()};
    gamecore::populate_workshop_slice(*h->world);
    return h;
}
// Stable geometry ABI: six bounds in meters, X/Y/Z min then X/Y/Z max.
// Index 0 is ground, 1 fence, 2 workshop wall.
GAMECORE_API int gamecore_world_box(int index, double* six_values, int capacity) {
    if(!six_values || capacity<6 || index<0 || index>2) return 0;
    const gamecore::Aabb boxes[]={
        {gamecore::Vec3(gamecore::WorldSliceLayout::GroundMinX,-0.1,gamecore::WorldSliceLayout::GroundMinZ),
         gamecore::Vec3(gamecore::WorldSliceLayout::GroundMaxX,0,gamecore::WorldSliceLayout::GroundMaxZ)},
        {gamecore::Vec3(gamecore::WorldSliceLayout::FenceMinX,gamecore::WorldSliceLayout::FenceMinY,gamecore::WorldSliceLayout::FenceMinZ),
         gamecore::Vec3(gamecore::WorldSliceLayout::FenceMaxX,gamecore::WorldSliceLayout::FenceMaxY,gamecore::WorldSliceLayout::FenceMaxZ)},
        {gamecore::Vec3(gamecore::WorldSliceLayout::WorkshopMinX,gamecore::WorldSliceLayout::WorkshopMinY,gamecore::WorldSliceLayout::WorkshopMinZ),
         gamecore::Vec3(gamecore::WorldSliceLayout::WorkshopMaxX,gamecore::WorldSliceLayout::WorkshopMaxY,gamecore::WorldSliceLayout::WorkshopMaxZ)}
    };
    const auto& b=boxes[index];
    six_values[0]=b.min.x; six_values[1]=b.min.y; six_values[2]=b.min.z;
    six_values[3]=b.max.x; six_values[4]=b.max.y; six_values[5]=b.max.z;
    return 1;
}
GAMECORE_API int gamecore_presentation_box_count() {
    return static_cast<int>(gamecore::workshop_presentation_boxes().size());
}
GAMECORE_API int gamecore_presentation_box(int index, char* name, int name_capacity,
                                           double* center_size, int values_capacity) {
    const auto& boxes=gamecore::workshop_presentation_boxes();
    if(index<0 || static_cast<std::size_t>(index)>=boxes.size() || !name ||
       name_capacity<=0 || !center_size || values_capacity<6) return 0;
    const auto& box=boxes[static_cast<std::size_t>(index)];
    const std::size_t required=box.name.size()+1;
    if(required>static_cast<std::size_t>(name_capacity)) return 0;
    std::memcpy(name,box.name.c_str(),required);
    center_size[0]=box.center.x; center_size[1]=box.center.y; center_size[2]=box.center.z;
    center_size[3]=box.size.x; center_size[4]=box.size.y; center_size[5]=box.size.z;
    return 1;
}
GAMECORE_API int gamecore_world_artifact(double* xyz, int capacity) {
    if(!xyz || capacity<3) return 0;
    xyz[0]=gamecore::WorldSliceLayout::ArtifactX;
    xyz[1]=gamecore::WorldSliceLayout::ArtifactY;
    xyz[2]=gamecore::WorldSliceLayout::ArtifactZ;
    return 1;
}
GAMECORE_API double gamecore_artifact_interaction_radius(GameCoreHandle* h) {
    if (!h) return 0.0;
    for (const auto& item : h->world->interactables())
        if (item.id == gamecore::WorldSliceLayout::ArtifactId) return item.radius;
    return 0.0;
}
GAMECORE_API void gamecore_destroy(GameCoreHandle* h) { if(!h)return; delete h->world; delete h; }
GAMECORE_API void gamecore_move(GameCoreHandle* h,double x,double z,std::uint64_t seq) {
    if(h) h->world->enqueue(gamecore::InputCommand(gamecore::InputCommand::Type::Move,x,0,z,seq));
}
GAMECORE_API void gamecore_jump(GameCoreHandle* h,std::uint64_t seq) {
    if(h) h->world->enqueue(gamecore::InputCommand(gamecore::InputCommand::Type::Jump,0,0,0,seq));
}
GAMECORE_API int gamecore_interact(GameCoreHandle* h,std::uint32_t id) { return h && h->world->interact(id) ? 1 : 0; }
GAMECORE_API int gamecore_interactable_activated(GameCoreHandle* h,std::uint32_t id) {
    if(!h) return 0;
    for(const auto& v:h->world->interactables()) {
        if(v.id==id) return v.activated?1:0;
    }
    return 0;
}
GAMECORE_API void gamecore_step(GameCoreHandle* h) { if(h)h->world->step(); }
GAMECORE_API int gamecore_player_state(GameCoreHandle* h, GameCorePlayerState* out_state) {
    if(!h || !out_state) return 0;
    const auto& p=h->world->player();
    out_state->x=p.transform.position.x; out_state->y=p.transform.position.y; out_state->z=p.transform.position.z;
    out_state->yaw=p.transform.yaw; out_state->velocity_x=p.velocity.x; out_state->velocity_y=p.velocity.y;
    out_state->velocity_z=p.velocity.z; out_state->grounded=p.grounded?1:0;
    return 1;
}
GAMECORE_API int gamecore_interactable_state(GameCoreHandle* h, std::uint32_t id, std::int32_t* activated) {
    if(!h || !activated) return 0;
    for(const auto& item:h->world->interactables()) if(item.id==id){ *activated=item.activated?1:0; return 1; }
    return 0;
}
GAMECORE_API double gamecore_player_x(GameCoreHandle* h) { return h?h->world->player().transform.position.x:0.0; }
GAMECORE_API double gamecore_player_y(GameCoreHandle* h) { return h?h->world->player().transform.position.y:0.0; }
GAMECORE_API double gamecore_player_z(GameCoreHandle* h) { return h?h->world->player().transform.position.z:0.0; }
GAMECORE_API int gamecore_player_grounded(GameCoreHandle* h) { return h&&h->world->player().grounded?1:0; }
GAMECORE_API int gamecore_snapshot_size(GameCoreHandle* h) { return h?static_cast<int>(h->world->save_snapshot().size()):0; }
GAMECORE_API int gamecore_snapshot_copy(GameCoreHandle* h,char* dst,int capacity) {
    if(!h||!dst||capacity<=0) return -1;
    const auto s=h->world->save_snapshot();
    if(capacity<static_cast<int>(s.size()))return -static_cast<int>(s.size());
    std::memcpy(dst,s.data(),s.size()); return static_cast<int>(s.size());
}
GAMECORE_API int gamecore_snapshot_load(GameCoreHandle* h,const char* src,int length) {
    if(!h||!src||length<=0) return 0;
    return h->world->load_snapshot(std::string(src,static_cast<std::size_t>(length)))?1:0;
}
}
