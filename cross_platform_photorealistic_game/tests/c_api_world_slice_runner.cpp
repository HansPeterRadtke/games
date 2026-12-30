// Exercise the exact C ABI that the Unity player calls, not just the C++ World API.
#include "game_core_c.h"
#include <cmath>
#include <cstdint>
#include <iostream>
#include <memory>
#include <string>
#include <vector>

extern "C" {
GameCoreHandle* gamecore_create();
void gamecore_destroy(GameCoreHandle*);
void gamecore_move(GameCoreHandle*,double,double,std::uint64_t);
void gamecore_jump(GameCoreHandle*,std::uint64_t);
int gamecore_interact(GameCoreHandle*,std::uint32_t);
int gamecore_interactable_activated(GameCoreHandle*,std::uint32_t);
void gamecore_step(GameCoreHandle*);
int gamecore_snapshot_size(GameCoreHandle*);
int gamecore_snapshot_copy(GameCoreHandle*,char*,int);
int gamecore_snapshot_load(GameCoreHandle*,const char*,int);
}

static bool near(double a,double b){return std::abs(a-b)<0.000001;}

int main(){
  using Handle=std::unique_ptr<GameCoreHandle,decltype(&gamecore_destroy)>;
  Handle world(gamecore_create(),gamecore_destroy);
  if(!world){std::cerr<<"C_API_WORLD_SLICE_FAIL create\n";return 1;}
  GameCorePlayerState start{};
  if(!gamecore_player_state(world.get(),&start)){std::cerr<<"C_API_WORLD_SLICE_FAIL start_state\n";return 2;}
  std::uint64_t sequence=0;
  for(int tick=0;tick<720;++tick){
    const double z=(tick>300 && tick<480)?0.35:0.0;
    gamecore_move(world.get(),1.0,z,++sequence);
    if(tick==90 || tick==330)gamecore_jump(world.get(),++sequence);
    gamecore_step(world.get());
  }
  GameCorePlayerState reached{};
  if(!gamecore_player_state(world.get(),&reached) || reached.x<3.0 || reached.x<=start.x+5.0){
    std::cerr<<"C_API_WORLD_SLICE_FAIL traversal\n";return 3;
  }
  if(gamecore_interact(world.get(),42)!=1 || gamecore_interactable_activated(world.get(),42)!=1){
    std::cerr<<"C_API_WORLD_SLICE_FAIL interaction\n";return 4;
  }
  const int bytes=gamecore_snapshot_size(world.get());
  if(bytes<=0){std::cerr<<"C_API_WORLD_SLICE_FAIL snapshot_size\n";return 5;}
  std::vector<char> snapshot(static_cast<std::size_t>(bytes));
  if(gamecore_snapshot_copy(world.get(),snapshot.data(),bytes)!=bytes){
    std::cerr<<"C_API_WORLD_SLICE_FAIL snapshot_copy\n";return 6;
  }
  for(int tick=0;tick<30;++tick){gamecore_move(world.get(),-1.0,0.0,++sequence);gamecore_step(world.get());}
  GameCorePlayerState changed{};
  if(!gamecore_player_state(world.get(),&changed) || near(changed.x,reached.x)){
    std::cerr<<"C_API_WORLD_SLICE_FAIL post_save_movement\n";return 7;
  }
  if(gamecore_snapshot_load(world.get(),snapshot.data(),bytes)!=1){
    std::cerr<<"C_API_WORLD_SLICE_FAIL snapshot_load\n";return 8;
  }
  GameCorePlayerState restored{};
  if(!gamecore_player_state(world.get(),&restored) ||
     !near(restored.x,reached.x) || !near(restored.y,reached.y) || !near(restored.z,reached.z) ||
     gamecore_interactable_activated(world.get(),42)!=1){
    std::cerr<<"C_API_WORLD_SLICE_FAIL restored_state\n";return 9;
  }
  std::cout<<"C_API_WORLD_SLICE_PASS traversed=1 interacted=1 saved=1 loaded=1"
           <<" start_x="<<start.x
           <<" reached_x="<<reached.x
           <<" changed_x="<<changed.x
           <<" restored_x="<<restored.x
           <<" restored_y="<<restored.y
           <<" restored_z="<<restored.z
           <<" restored_grounded="<<restored.grounded
           <<" restored_interactable_42="<<(gamecore_interactable_activated(world.get(),42)==1?1:0)
           <<" save_bytes="<<bytes<<"\n";
  std::cout<<"C_API_WORLD_SLICE_RECEIPT {\"schema\":\"world-slice-receipt-v1\","
           <<"\"start_x\":"<<start.x<<","
           <<"\"reached_x\":"<<reached.x<<","
           <<"\"changed_x\":"<<changed.x<<","
           <<"\"restored_x\":"<<restored.x<<","
           <<"\"restored_y\":"<<restored.y<<","
           <<"\"restored_z\":"<<restored.z<<","
           <<"\"grounded\":"<<restored.grounded<<","
           <<"\"interactable_42\":1,"
           <<"\"save_bytes\":"<<bytes<<"}\n";
  return 0;
}
