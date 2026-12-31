# WorkManager (used by Google Mobile Ads) creates its Room database by reflection.
# Without this, R8 removes the constructor and the app crashes at launch.
-keep class * extends androidx.room.RoomDatabase { <init>(); }
