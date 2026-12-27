<?php

use Illuminate\Support\Facades\Route;

Route::get('/', function () {
    return view('welcome');
});

// The commit of the running build, checked by the CI deploy job after the server pulled the new image.
Route::get('/version', fn () => response()->json([
    'commit' => config('app.commit'),
    'environment' => app()->environment(),
]));
