#include <cstdint>
#include <cmath>
#include <iostream>
#include <cstddef>
#include <type_traits>
#include <set>
#include <string>
#include "../core/game_core_c.h"

extern "C" {
struct GameCoreHandle;
GameCoreHandle* gamecore_create();
int gamecore_world_box(int,double*,int);
int gamecore_world_artifact(double*,int);
double gamecore_artifact_interaction_radius(GameCoreHandle*);
int gamecore_presentation_box_count();
int gamecore_presentation_box(int,char*,int,double*,int);
void gamecore_destroy(GameCoreHandle*);
void gamecore_move(GameCoreHandle*,double,double,std::uint64_t);
void gamecore_jump(GameCoreHandle*,std::uint64_t);
int gamecore_interact(GameCoreHandle*,std::uint32_t);
int gamecore_interactable_activated(GameCoreHandle*,std::uint32_t);
void gamecore_step(GameCoreHandle*);
double gamecore_player_x(GameCoreHandle*);
double gamecore_player_y(GameCoreHandle*);
double gamecore_player_z(GameCoreHandle*);
int gamecore_player_grounded(GameCoreHandle*);
int gamecore_snapshot_size(GameCoreHandle*);
int gamecore_snapshot_copy(GameCoreHandle*,char*,int);
int gamecore_snapshot_load(GameCoreHandle*,const char*,int);
}

static_assert(std::is_standard_layout<GameCorePlayerState>::value, "GameCorePlayerState must be standard-layout");
static_assert(sizeof(GameCorePlayerState)==64, "GameCorePlayerState size must match C# sequential marshaling");
static_assert(offsetof(GameCorePlayerState,x)==0, "x ABI offset");
static_assert(offsetof(GameCorePlayerState,y)==8, "y ABI offset");
static_assert(offsetof(GameCorePlayerState,z)==16, "z ABI offset");
static_assert(offsetof(GameCorePlayerState,yaw)==24, "yaw ABI offset");
static_assert(offsetof(GameCorePlayerState,velocity_x)==32, "velocity_x ABI offset");
static_assert(offsetof(GameCorePlayerState,velocity_y)==40, "velocity_y ABI offset");
static_assert(offsetof(GameCorePlayerState,velocity_z)==48, "velocity_z ABI offset");
static_assert(offsetof(GameCorePlayerState,grounded)==56, "grounded ABI offset");

static void require(bool ok,const char* why) {
    if(!ok) { std::cerr << "FAIL " << why << "\n"; std::exit(1); }
}

int main() {
    double box[6]={};
    require(gamecore_world_box(1,box,6)==1,"fence geometry query");
    require(box[0]==0.0 && box[3]==0.35 && box[4]==0.8,"shared fence bounds");
    require(gamecore_world_box(9,box,6)==0,"out-of-range geometry rejected");
    require(gamecore_world_box(1,box,5)==0,"undersized geometry buffer rejected");
    double artifact[3]={};
    require(gamecore_world_artifact(artifact,3)==1,"artifact geometry query");
    require(artifact[0]==3.5 && artifact[1]==0.9,"shared artifact position");
    const int presentation_count=gamecore_presentation_box_count();
    require(presentation_count==45,"shared presentation table count");
    char presentation_name[64]={};
    double presentation_values[6]={};
    std::set<std::string> presentation_names;
    bool found_workbench_top=false, found_safety_stripe=false;
    for(int i=0;i<presentation_count;i++) {
        require(gamecore_presentation_box(i,presentation_name,sizeof(presentation_name),presentation_values,6)==1,
                "shared presentation table item query");
        require(presentation_names.insert(presentation_name).second,"unique shared presentation name");
        for(int axis=0;axis<6;axis++)
            require(std::isfinite(presentation_values[axis]),"finite shared presentation geometry");
        require(presentation_values[3]>0 && presentation_values[4]>0 && presentation_values[5]>0,
                "positive shared presentation dimensions");
        if(std::string(presentation_name)=="WorkbenchTop") {
            found_workbench_top=true;
            require(presentation_values[0]==3.5 && presentation_values[1]==.96 && presentation_values[2]==0 &&
                    presentation_values[3]==1.38 && presentation_values[4]==.11 && presentation_values[5]==1.2,
                    "shared workbench top geometry");
        }
        if(std::string(presentation_name)=="SafetyStripe") {
            found_safety_stripe=true;
            require(presentation_values[0]==4.53 && presentation_values[1]==.10 && presentation_values[2]==0 &&
                    presentation_values[3]==.07 && presentation_values[4]==.18 && presentation_values[5]==3.8,
                    "shared safety stripe geometry");
        }
    }
    require(found_workbench_top && found_safety_stripe,"required shared presentation parts present");
    require(gamecore_presentation_box(-1,presentation_name,sizeof(presentation_name),presentation_values,6)==0,
            "negative presentation index rejected");
    require(gamecore_presentation_box(presentation_count,presentation_name,sizeof(presentation_name),presentation_values,6)==0,
            "out-of-range presentation index rejected");
    require(gamecore_presentation_box(0,presentation_name,1,presentation_values,6)==0,
            "undersized presentation name rejected");
    require(gamecore_presentation_box(0,presentation_name,sizeof(presentation_name),presentation_values,5)==0,
            "undersized presentation geometry rejected");
    require(gamecore_presentation_box(0,nullptr,sizeof(presentation_name),presentation_values,6)==0,
            "null presentation name rejected");
    require(gamecore_presentation_box(0,presentation_name,sizeof(presentation_name),nullptr,6)==0,
            "null presentation geometry rejected");
    GameCorePlayerState absent{};
    std::int32_t absent_active=-1;
    require(gamecore_player_state(nullptr,&absent)==0,"null world state rejected");
    require(gamecore_interactable_state(nullptr,42,&absent_active)==0,"null world interactable rejected");
    GameCoreHandle* world=gamecore_create();
    require(gamecore_artifact_interaction_radius(world)>1.0,"artifact interaction radius query");
    require(gamecore_artifact_interaction_radius(nullptr)==0.0,"null world radius rejected");
    require(world!=nullptr,"create");
    require(gamecore_player_state(world,nullptr)==0,"null state buffer rejected");
    require(gamecore_interactable_state(world,42,nullptr)==0,"null interactable buffer rejected");
    require(gamecore_interactable_state(world,999,&absent_active)==0,"missing interactable rejected");
    require(absent_active==-1,"missing interactable leaves output untouched");
    for(std::uint64_t i=0;i<40;++i) {
        gamecore_move(world,1,0,i+1);
        gamecore_step(world);
    }
    require(gamecore_player_x(world)<0.0,"collision");
    gamecore_jump(world,1000);
    for(int i=0;i<8;++i) gamecore_step(world);
    require(gamecore_player_grounded(world)==0,"jump");
    GameCorePlayerState airborne{};
    require(gamecore_player_state(world,&airborne)==1 && airborne.grounded==0 && airborne.velocity_y>0,
            "airborne state bridge");
    for(std::uint64_t i=0;i<60;++i) {
        gamecore_move(world,1,0,1001+i);
        gamecore_step(world);
    }
    require(gamecore_player_x(world)>1.0,"jump over fence and reach workbench");
    require(gamecore_interact(world,42)==1,"interact in range");
    require(gamecore_interactable_activated(world,42)==1,"interaction state");
    GameCorePlayerState state{};
    require(gamecore_player_state(world,&state)==1,"player state bridge");
    require(std::abs(state.x-gamecore_player_x(world))<1e-12 && std::abs(state.y-gamecore_player_y(world))<1e-12 && std::abs(state.z-gamecore_player_z(world))<1e-12,"player state position bridge");
    require(state.grounded==1,"player state grounded bridge");
    std::int32_t activated=0;
    require(gamecore_interactable_state(world,42,&activated)==1 && activated==1,"interactable state bridge");
    const int size=gamecore_snapshot_size(world);
    require(size>0,"snapshot size");
    char* bytes=new char[size];
    require(gamecore_snapshot_copy(world,bytes,size)==size,"snapshot copy");
    GameCoreHandle* restored=gamecore_create();
    require(gamecore_snapshot_load(restored,bytes,size)==1,"snapshot load");
    require(gamecore_interactable_activated(restored,42)==1,"interaction persisted");
    require(gamecore_snapshot_load(restored,"bad",3)==0,"bad C ABI snapshot rejected");
    require(gamecore_interactable_activated(restored,42)==1,"C ABI failed load preserves interaction");
    require(std::abs(gamecore_player_x(restored)-gamecore_player_x(world))<1e-12,"player transform persisted");
    gamecore_destroy(restored);
    gamecore_destroy(world);
    delete[] bytes;
    std::cout << "PASS C ABI movement, collision, jump, interaction, snapshot\n";
}
